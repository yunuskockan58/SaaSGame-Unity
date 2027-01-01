using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Office;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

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
        public static readonly Color Glass = MenuStyle071.Hex("#FFFFFFF2");
        public static readonly Color GlassSheet = MenuStyle071.Hex("#FAFBFCF7");
        public static readonly Color GlassSoft = MenuStyle071.Hex("#FFFFFF");
        public static readonly Color Hairline = MenuStyle071.Hex("#D3D9E3");
        public static readonly Color TextPri = MenuStyle071.Hex("#1F2430");
        public static readonly Color TextSec = MenuStyle071.Hex("#414A5C");
        public static readonly Color Emerald = MenuStyle071.Hex("#14532D");
        public static readonly Color Amber = MenuStyle071.Hex("#78350F");
        public static readonly Color Coral = MenuStyle071.Hex("#881337");
        public static readonly Color Ice = MenuStyle071.Hex("#2F6FD0");
        public static readonly Color Head = MenuStyle071.Hex("#2F6FD0");
        public static readonly Color HeadLip = MenuStyle071.Hex("#2A5FB5");
        public static readonly Color OnPrimary = MenuStyle071.Hex("#F1F5F9");
        public static readonly Color Aqua = Ice;

        private static readonly Regex MarkerD = new Regex("%d", RegexOptions.Compiled);

        public string SocialId = "";
        public string EquipId = "";
        public int SocialRevision = -1;
        public bool SocialReachable = false;
        public string StationId = "";
        public string WorkerId = "";
        public string Feedback = "";
        public float Elapsed = 0f;
        public string CardStamp = "";
        [NonSerialized] public RectTransform Card;
        [NonSerialized] public CalloutLineGraphic CalloutNode;
        [NonSerialized] public Dictionary<string, (RectTransform Fill, TextMeshProUGUI Value)> NeedsRows = new Dictionary<string, (RectTransform, TextMeshProUGUI)>();

        public sealed class CalloutLineGraphic : MaskableGraphic
        {
            public bool HasLine;
            public Vector2 Pin;
            public Vector2 Attach;
            public Color Accent = new Color(0.22f, 0.74f, 0.97f, 1f);

            private static Vector2 ToLocal(Vector2 topLeft) => new Vector2(topLeft.x, -topLeft.y);

            private static void AddQuadSegment(VertexHelper vh, Vector2 a, Vector2 b, float halfWidth, Color col)
            {
                var diff = b - a;
                var len = diff.magnitude;
                if (len <= 0.001f) return;
                var perp = new Vector2(-diff.y, diff.x) * (halfWidth / len);
                var idx = vh.currentVertCount;
                vh.AddVert(ToLocal(a - perp), col, Vector4.zero);
                vh.AddVert(ToLocal(a + perp), col, Vector4.zero);
                vh.AddVert(ToLocal(b + perp), col, Vector4.zero);
                vh.AddVert(ToLocal(b - perp), col, Vector4.zero);
                vh.AddTriangle(idx, idx + 1, idx + 2);
                vh.AddTriangle(idx, idx + 2, idx + 3);
            }

            private static void AddCircle(VertexHelper vh, Vector2 center, float radius, Color col, int segs = 16)
            {
                var baseIdx = vh.currentVertCount;
                vh.AddVert(ToLocal(center), col, Vector4.zero);
                for (var i = 0; i <= segs; i++)
                {
                    var ang = (i / (float)segs) * Mathf.PI * 2f;
                    var pt = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius;
                    vh.AddVert(ToLocal(pt), col, Vector4.zero);
                }
                for (var i = 0; i < segs; i++)
                    vh.AddTriangle(baseIdx, baseIdx + 1 + i, baseIdx + 2 + i);
            }

            private static void AddRing(VertexHelper vh, Vector2 center, float radius, float thickness, Color col, int segs = 24)
            {
                var rIn = Mathf.Max(0.1f, radius - thickness * 0.5f);
                var rOut = radius + thickness * 0.5f;
                var baseIdx = vh.currentVertCount;
                for (var i = 0; i <= segs; i++)
                {
                    var ang = (i / (float)segs) * Mathf.PI * 2f;
                    var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    vh.AddVert(ToLocal(center + dir * rIn), col, Vector4.zero);
                    vh.AddVert(ToLocal(center + dir * rOut), col, Vector4.zero);
                }
                for (var i = 0; i < segs; i++)
                {
                    var v0 = baseIdx + i * 2;
                    vh.AddTriangle(v0, v0 + 1, v0 + 3);
                    vh.AddTriangle(v0, v0 + 3, v0 + 2);
                }
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                if (!HasLine) return;

                var lineCol = new Color(Accent.r, Accent.g, Accent.b, 0.82f);
                var stubDx = Pin.x < Attach.x ? -22f : 22f;
                var stub = new Vector2(Attach.x + stubDx, Attach.y);
                if (Mathf.Abs(Pin.y - Attach.y) < 10f || Mathf.Abs(Pin.x - Attach.x) < 30f)
                {
                    AddQuadSegment(vh, Attach, Pin, 0.8f, lineCol);
                }
                else
                {
                    AddQuadSegment(vh, Attach, stub, 0.8f, lineCol);
                    AddQuadSegment(vh, stub, Pin, 0.8f, lineCol);
                }

                AddRing(vh, Pin, 6.0f, 1.3f, new Color(Accent.r, Accent.g, Accent.b, 0.38f));
                AddCircle(vh, Pin, 3.6f, MenuStyle071.Hex("#2F6FD0"));
                AddCircle(vh, Pin, 2.2f, MenuStyle071.Hex("#f4f7fb"));
                AddCircle(vh, Attach, 2.4f, lineCol);
            }
        }

        private static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        private static string FormatPercentD(string fmt, int val) => MarkerD.Replace(fmt ?? "", val.ToString(), 1);

        private static int ClampCardY(Menu080 sc, int preferred, int h)
        {
            var minY = sc.Paper != null && sc.Paper.Find("EmergencyStrip") != null ? 98 : 88;
            var maxBottom = 652;
            return Mathf.Clamp(preferred, minY, Mathf.Max(minY, maxBottom - h));
        }

        private static RectTransform GlassCard(Transform parent, int x, int y, int w, int h, Color fill, string name = "QuickCard")
        {
            var rt = UiHelpers.CreatePanel(name, parent, fill);
            MenuStyle071.ApplyRounded(rt.GetComponent<Image>());
            MenuStyle071.Place(rt, x, y, w, h);
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = Hairline;
            outline.effectDistance = new Vector2(1f, -1f);
            return rt;
        }

        private Vector3 SelectedWorldPos(Menu080 sc)
        {
            if (sc == null || sc.StudioSet == null) return new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            if (!string.IsNullOrEmpty(WorkerId))
            {
                var idx = WorkerIndex(sc, WorkerId);
                if (idx >= 0 && sc.Crew != null && idx < sc.Crew.Records.Count)
                {
                    var rec = sc.Crew.Records[idx];
                    return new Vector3((float)rec.GetDouble("x", 0.0), 1.32f, (float)rec.GetDouble("z", 0.0));
                }
                return new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            }

            var id = !string.IsNullOrEmpty(EquipId) ? EquipId
                : (!string.IsNullOrEmpty(SocialId) ? SocialId : StationId);
            if (string.IsNullOrEmpty(id)) return new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var item = sc.Data().GetDict("items").GetDict(id);
            if (item.Count == 0) return new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var basePos = sc.StudioSet.Center(item);
            var k = item.GetString("kind", "");
            var hOff = k switch
            {
                "rack" => 1.15f,
                "ac" => item.GetInt("tier", 0) == 0 ? WallView.AcY + 0.15f : 0.70f,
                "pc" => 0.92f,
                "sofa" => 0.55f,
                "snack" => 0.95f,
                "kitchen" => 1.20f,
                "toilet" => 1.90f,
                "meeting" => 0.80f,
                "ops_kiosk" => 1.12f,
                _ => 0.85f,
            };
            return basePos + new Vector3(0f, hOff, 0f);
        }

        public void SyncCallout(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            var showLine = Active() && sc.Stage == "play" && !sc.Building && !sc.Walk
                && string.IsNullOrEmpty(sc.ConfirmAction)
                && Card != null && Card.gameObject.activeInHierarchy;

            if (CalloutNode == null || CalloutNode.transform.parent != sc.Paper)
            {
                if (!showLine) return;
                var go = new GameObject("ARCalloutOverlay", typeof(RectTransform), typeof(CalloutLineGraphic));
                go.transform.SetParent(sc.Paper, false);
                var rt = go.GetComponent<RectTransform>();
                MenuStyle071.Place(rt, 0, 0, 1280, 720);
                CalloutNode = go.GetComponent<CalloutLineGraphic>();
                CalloutNode.raycastTarget = false;
                if (Card != null && Card.parent == sc.Paper)
                    go.transform.SetSiblingIndex(Mathf.Max(0, Card.GetSiblingIndex()));
            }
            else if (Card != null && Card.parent == sc.Paper && CalloutNode.transform.GetSiblingIndex() > Card.GetSiblingIndex())
            {
                CalloutNode.transform.SetSiblingIndex(Mathf.Max(0, Card.GetSiblingIndex()));
            }

            if (!showLine)
            {
                if (CalloutNode.HasLine)
                {
                    CalloutNode.HasLine = false;
                    CalloutNode.SetVerticesDirty();
                }
                return;
            }

            var cam = sc.IsoCamera ?? Camera.main;
            var worldPos = SelectedWorldPos(sc);
            if (cam == null || !IsFinite(worldPos))
            {
                if (CalloutNode.HasLine)
                {
                    CalloutNode.HasLine = false;
                    CalloutNode.SetVerticesDirty();
                }
                return;
            }

            var sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f)
            {
                if (CalloutNode.HasLine)
                {
                    CalloutNode.HasLine = false;
                    CalloutNode.SetVerticesDirty();
                }
                return;
            }

            var canvas = sc.Paper.GetComponentInParent<Canvas>();
            var uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(sc.Paper, new Vector2(sp.x, sp.y), uiCam, out var localPt))
                return;

            var rawPin = new Vector2(localPt.x + 640f, 360f - localPt.y);
            if (rawPin.x < -80f || rawPin.x > 1360f || rawPin.y < -80f || rawPin.y > 800f)
            {
                if (CalloutNode.HasLine)
                {
                    CalloutNode.HasLine = false;
                    CalloutNode.SetVerticesDirty();
                }
                return;
            }

            var pin = new Vector2(Mathf.Clamp(rawPin.x, 24f, 1256f), Mathf.Clamp(rawPin.y, 94f, 648f));
            var cpos = new Vector2(Card.anchoredPosition.x, -Card.anchoredPosition.y);
            var csize = Card.sizeDelta;
            var attachX = pin.x < cpos.x + csize.x * 0.5f ? cpos.x : cpos.x + csize.x;
            var attachY = Mathf.Clamp(pin.y, cpos.y + 22f, cpos.y + csize.y - 22f);
            var attach = new Vector2(attachX, attachY);
            var col = !string.IsNullOrEmpty(EquipId) ? Amber : (!string.IsNullOrEmpty(SocialId) ? Emerald : Ice);

            if (!CalloutNode.HasLine || Vector2.Distance(CalloutNode.Pin, pin) > 0.5f
                || Vector2.Distance(CalloutNode.Attach, attach) > 0.5f || CalloutNode.Accent != col)
            {
                CalloutNode.HasLine = true;
                CalloutNode.Pin = pin;
                CalloutNode.Attach = attach;
                CalloutNode.Accent = col;
                CalloutNode.SetVerticesDirty();
            }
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
            if (CalloutNode != null) NodeHelpers.SafeDestroy(CalloutNode.gameObject);
            CalloutNode = null;
            NeedsRows.Clear();
            CardStamp = "";
        }

        public void Close(Menu080 sc)
        {
            Clear();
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
            track.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(track, 12, 38, 322, 4);
            var fill = UiHelpers.CreatePanel("Fill", track, stateCol);
            fill.GetComponent<Image>().raycastTarget = false;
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
            SyncCallout(sc);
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
                Feedback = sc.TextReason(r.GetString("reason", ""));
            sc.Refresh();
        }

        public void OpenSocial(Menu080 sc, string id)
        {
            var kind = sc.Data().GetDict("items").GetDict(id).GetString("kind", "");
            if (!StudioNavigation.SocialKind(kind) && kind != "ops_kiosk") return;
            Clear();
            SocialId = id;
            sc.SelectedItem = id;
            sc.Refresh();
        }

        public string PlacementTip(Menu080 sc, string kind) => kind switch
        {
            "sofa" => sc.Tx("Önünü açık bırak: çalışan burada oturarak enerji toplar ve stres atar.", "Leave the front clear: staff sit here to recover energy and ease stress."),
            "snack" => sc.Tx("Önünü açık bırak: aç çalışan su ve atıştırmalık için mola verebilir.", "Leave the front clear: hungry staff can stop here for a drink and a snack."),
            "kitchen" => sc.Tx("Önünü açık bırak: aç çalışan burada yemek yer; açlık atıştırmalıktan hızlı geçer.", "Leave the front clear: hungry staff eat here, and it eases hunger faster than a snack."),
            "toilet" => sc.Tx("Kapısının önünü açık bırak: çalışanlar günde birkaç kez kullanır, stresleri azalır.", "Leave the door clear: staff use it a few times a day and it lowers their stress."),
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
            ShortLine(sc, Card, "QuickTitle", sc.ProductName(k), 16, 35, 290, 35, 22, TextPri);
            Command(sc, Card, "QuickClose", "×", () => Close(sc), 314, 9, 44);

            var info = GlassCard(Card, 14, 82, 346, 96, GlassSoft, "SocialInfo");
            ShortLine(sc, info, "QuickSocialStatus", "", 11, 6, 324, 26, 15, Ice);
            ShortLine(sc, info, "QuickSocialUse", "", 11, 35, 324, 22, 14, TextPri);
            ShortLine(sc, info, "QuickSocialCondition", "", 11, 63, 324, 23, 14, TextSec);
            ShortLine(sc, Card, "QuickEffectLabel", sc.Tx("OYUNA ETKİSİ", "GAMEPLAY EFFECT"), 17, 194, 338, 22, 12, Emerald);

            var effect = k switch
            {
                "sofa" => sc.Tx("Oturarak dinlenmek enerjiyi artırır.\nStres normal moladan hızlı azalır.", "Resting here restores energy.\nStress falls faster than on a normal break."),
                "snack" => sc.Tx("Kısa mola açlığı azaltır ve motivasyonu\ndestekler. Öğle arasını beklemek gerekmez.", "Short breaks ease hunger and support\nmorale without waiting for lunch."),
                "kitchen" => sc.Tx("Yemek molası açlığı hızlı giderir ve\nmotivasyonu destekler. Öğlen de kullanılır.", "A meal eases hunger fast and supports\nmorale. Staff also come here at lunch."),
                "toilet" => sc.Tx("Kısa bir mola stresi azaltır.\nIşık kırmızıysa içerisi doludur.", "A short visit lowers stress.\nA red light means it is in use."),
                "ops_kiosk" => PlacementTip(sc, k),
                "meeting" => sc.Tx("Analiz ve Tasarım daha hızlı ilerler.\nDiğer aşamaların hızı değişmez.", "Analysis and Design progress faster.\nOther stages keep their normal pace."),
                _ => "",
            };
            var detail = k switch
            {
                "sofa" => sc.Tx("1 kişilik · Dinlenirken üretim yok", "1 seat · No production while resting"),
                "snack" => sc.Tx("1 kişilik · Mola sırasında üretim yok", "1 serving point · No production on break"),
                "kitchen" => sc.Tx("1 kişilik · Yemek sırasında üretim yok", "1 place · No production during a meal"),
                "toilet" => sc.Tx("1 kişilik · İçerideyken üretim yok", "1 person · No production while inside"),
                "ops_kiosk" => sc.Tx("Etki istasyon erişimine bağlıdır · Birikmez", "Requires station access · Does not stack"),
                "meeting" => MeetingLine(sc, false),
                _ => "",
            };

            var body = ShortLine(sc, Card, "QuickSocialEffect", effect, 16, 219, 341, 63, 16, MenuStyle071.Ink);
            body.textWrappingMode = TextWrappingModes.Normal;
            ShortLine(sc, Card, "QuickSocialDetail", detail, 16, 284, 341, 24, 14, MenuStyle071.Muted);
            Command(sc, Card, "QuickMove", sc.Tx("Taşı", "Move"), () => EditStation(sc, SocialId, "move"), 14, 315, 168);
            Command(sc, Card, "QuickDepot", sc.Tx("Depoya al", "Store"), () => EditStation(sc, SocialId, "store"), 190, 315, 170);
            UpdateSocial(sc);
            SyncCallout(sc);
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
            var version = HashCode.Combine(
                d.GetInt("scope", 0),
                d.GetBool("annex_floor", false),
                d.GetList("log").Count,
                JsonHelper.Stringify(item.GetList("pos")),
                item.GetInt("rot", 0));
            if (SocialRevision != version)
            {
                SocialRevision = version;
                var entrySys = new System.Numerics.Vector3(Entry.x, Entry.y, Entry.z);
                var spot = kind == "ops_kiosk"
                    ? StudioNavigation.KioskSpot(d, entrySys, item)
                    : StudioNavigation.SocialSpot(d, entrySys, item);
                SocialReachable = float.IsFinite(spot.X) && float.IsFinite(spot.Y) && float.IsFinite(spot.Z);
            }

            var state = SocialReachable ? sc.Tx("Erişilebilir", "Accessible") : sc.Tx("Erişim yok", "No accessible approach");
            var use = SocialReachable ? sc.Tx("Kullanıma hazır", "Available now") : sc.Tx("Erişim için yerleşimi değiştir", "Move the item to restore access");
            if (kind == "meeting" && SocialReachable) use = sc.Tx("Ekip bonusu etkin · Birikmez", "Team bonus active · Does not stack");
            if (sc.Crew != null)
            {
                for (var i = 0; i < sc.Crew.Records.Count; i++)
                {
                    var w = sc.Crew.Records[i];
                    var mode = w.GetString("mode", "");
                    if (w.GetString("social_id", "") != SocialId || w.GetString("goal", "") != StudioNavigation.SocialGoal(kind) || (mode != "walking" && mode != "break"))
                        continue;
                    var who = i < sc.Crew.Members.Count ? sc.Crew.Members[i].GetString("name", "") : "";
                    use = (mode == "walking" ? sc.Tx("Yolda: ", "On the way: ") : sc.Tx("Kullanıyor: ", "In use: ")) + who;
                    break;
                }
            }
            var quote = CompanyInventory.Quote(sc.Sim.State, SocialId);
            var cond = string.Format(sc.Tx("Kondisyon: {0:F2} / 100", "Condition: {0:F2} / 100"), quote.GetDouble("condition", 0.0));

            SetChildText(Card, "QuickSocialStatus", state);
            SetChildText(Card, "QuickSocialUse", use);
            SetChildText(Card, "QuickSocialCondition", cond);

            if (kind == "ops_kiosk")
            {
                int count = 0, working = 0, covered = 0, affected = 0;
                if (sc.Crew != null)
                {
                    for (var i = 0; i < sc.Crew.Members.Count; i++)
                    {
                        if (sc.Crew.Members[i].Count == 0) continue;
                        count++;
                        var atWork = sc.OfficeHudRef.WorkerState(sc, i) == "work";
                        if (atWork) working++;
                        var sid = i < sc.Crew.StationIds.Count ? sc.Crew.StationIds[i] : "";
                        if (!string.IsNullOrEmpty(sid) && WorkstationConditions.Measure(sc.Sim.State, sid).GetBool("ops_kiosk_access", false))
                        {
                            covered++;
                            if (atWork) affected++;
                        }
                    }
                }
                var system = sc.Tx("Bağlı sistem yok", "No connected system");
                if (sc.Sim.Hosts.Count > 0 || sc.Sim.Management.Count > 0)
                    system = sc.EquipmentFault() ? sc.Tx("Arızalı", "Fault") : (sc.EquipmentOn() ? sc.Tx("Çevrimiçi", "Online") : sc.Tx("Kapalı", "Offline"));
                var zone = sc.Sim.Hosts.GetDict("plant");
                if (zone.ContainsKey("temp")) system += $" · {zone.GetDouble("temp", 22.0):F1} °C";

                SetChildText(Card, "QuickSocialStatus", string.Format(sc.Tx("Destek kuyruğu: {0}   ·   Ekip işte: {1}/{2}", "Support queue: {0}   ·   Working: {1}/{2}"), sc.Sim.Queue, working, count));
                SetChildText(Card, "QuickSocialUse", sc.Tx("Sistem: ", "System: ") + system);
                SetChildText(Card, "QuickSocialCondition", state + "   ·   " + cond);

                var reduction = Mathf.RoundToInt(100f * (float)CrewNeeds.KioskQueueRelief);
                var active = SocialReachable && sc.Sim.Queue > 3 && affected > 0;
                SetChildText(Card, "QuickSocialEffect", string.Format(sc.Tx("Kuyruk >3: erişebilen çalışanlarda\nkuyruktan gelen stres %{0} azalır.", "Queue >3: staff with access gain\n{0}% less backlog stress."), reduction));
                SetChildText(Card, "QuickSocialDetail", (active ? sc.Tx("Etkin", "Active") : sc.Tx("Beklemede", "Standby"))
                    + string.Format(sc.Tx(" · Erişen istasyonlu çalışan: {0}/{1}", " · Assigned staff with access: {0}/{1}"), covered, count));
            }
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

        public void EquipmentBlock(Menu080 sc, Dictionary<string, object> f, int y, string speed = "")
        {
            var summary = speed ?? "";
            if (f != null && f.Count > 0)
            {
                if (!string.IsNullOrEmpty(summary)) summary += "   ·   ";
                summary += string.Format(sc.Tx("Ekipman uyumu %{0}", "Equipment fit {0}%"), Mathf.RoundToInt((float)f.GetDouble("satisfaction", 0.0)));
            }
            ShortLine(sc, Card, "QuickFit", summary, 15, y, 344, 20, 14, Aqua);
            if (f == null || f.Count == 0) return;

            var missing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var partObj in f.GetList("missing"))
            {
                if (partObj is Dictionary<string, object> part)
                    missing.Add(part.GetString("kind", ""));
            }

            var req = f.GetDict("required");
            int i = 0;
            foreach (var kv in req)
            {
                var gap = missing.Contains(kv.Key);
                var title = (gap ? sc.Tx("Eksik: ", "Missing: ") : sc.Tx("Tam: ", "Met: "))
                    + sc.ProductName(kv.Key) + " " + (Convert.ToInt32(kv.Value) + 1);
                ShortLine(sc, Card, $"QuickRequirement{i}", title, 15 + (i % 2) * 174, y + 21 + (i / 2) * 21, 171, 20, 14, gap ? MenuStyle071.Gold : MenuStyle071.Ink);
                i++;
            }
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
            var b = sc.Btn(id, title, fn, x, y, w, 40, hot, p);
            MenuStyle071.ApplyButtonColors(
                b,
                hot ? Head : GlassSoft,
                hot ? MenuStyle071.Hex("#3D7FE0") : MenuStyle071.Hex("#E8ECF3"),
                hot ? MenuStyle071.Hex("#24549F") : MenuStyle071.Hex("#DCE2EC"),
                MenuStyle071.Hex("#E1E5EC99"),
                hot ? HeadLip : Hairline,
                hot ? OnPrimary : TextPri,
                MenuStyle071.Hex("#566177"),
                13,
                true);
            var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.overflowMode = TextOverflowModes.Ellipsis;
            }
            return b;
        }

        private static TMP_Dropdown Picker(Transform p, string id, IReadOnlyList<string> options, int x, int y, int w)
        {
            var dd = UiHelpers.CreateDropdown(p, id, options, GlassSoft, Hairline, TextPri, 13);
            MenuStyle071.Place(dd.GetComponent<RectTransform>(), x, y, w, 40);
            return dd;
        }

        public string InfoStamp(Menu080 sc, string desk, string who)
        {
            var d = sc.Sim.Office;
            var live = "";
            var i = WorkerIndex(sc, who);
            if (i >= 0 && sc.Crew != null && i < sc.Crew.Records.Count)
            {
                live = $"{sc.OfficeHudRef.WorkerState(sc, i)}/{sc.Crew.DutyFor(i)}";
                if (!string.IsNullOrEmpty(WorkerId))
                {
                    var eff = HrUi.Effects(sc, i);
                    live += $"{eff.Title}|{eff.Detail}|{eff.Link}|{eff.Warning}";
                }
            }
            if (!string.IsNullOrEmpty(desk) && sc.Data().GetDict("items").ContainsKey(desk))
            {
                if (!string.IsNullOrEmpty(StationId))
                {
                    live += HrUi.MentorHint(sc, desk);
                    live += $"|desk:{sc.Data().GetDict("items").GetDict(desk).GetInt("tier", 0)}:{sc.Sim.Cash}";
                }
                var c = WorkstationConditions.Measure(sc.Sim.State, desk);
                live += $"|{c.GetDouble("climate", 22.0):F1}/{c.GetDouble("noise", 0.0):F2}/{c.GetDouble("net_speed", 1.0):F2}/{c.GetDouble("need_rate", 1.0):F2}";
                if (!string.IsNullOrEmpty(c.GetString("complaint", "")))
                    live += $"|{WorkstationConditions.Exposure(sc.Sim.State).GetDict("affected").Count}";
                var pcId = DeskPcId(sc.Data(), desk);
                if (!string.IsNullOrEmpty(pcId))
                    live += $"|pc:{Mathf.RoundToInt((float)EquipmentMaintenance.Condition(sc.Sim.State, pcId))}:{EquipmentMaintenance.Status(sc.Sim.State, pcId)}";
            }
            return $"{live}|{desk}|{who}|{HybridDesk.Window(d.GetInt("day", 1), d.GetDouble("minute", 540.0))}|{JsonHelper.Stringify(sc.Data().GetDict("desk_slots"))}|{sc.Data().GetDict("items").GetDict(desk).GetString("worker", "")}";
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
            var hint = !string.IsNullOrEmpty(StationId) ? HrUi.MentorHint(sc, desk) : "";
            var hasPc = !string.IsNullOrEmpty(StationId) && !string.IsNullOrEmpty(DeskPcId(sc.Data(), desk));
            var extra = !string.IsNullOrEmpty(WorkerId) ? 56 : ((hasPc ? 48 : 0) + (!string.IsNullOrEmpty(hint) ? 24 : 0));
            var ch = 446 + extra;
            var topY = ClampCardY(sc, 134 - extra / 2, ch);
            Card = GlassCard(sc.Paper, 886, topY, 374, ch, GlassSheet, "QuickInspector");
            NeedsRows.Clear();
            CardStamp = InfoStamp(sc, desk, who);
            ShortLine(sc, Card, "QuickKind", !string.IsNullOrEmpty(WorkerId) ? $"{sc.Tx("PERSONEL", "STAFF")} · {HrUi.Role(sc, e.GetString("role", ""))}" : sc.Tx("İSTASYON", "WORKSTATION"), 15, 8, 250, 22, 12, Ice);
            var leadBadge = !string.IsNullOrEmpty(WorkerId) && PoliciesPanel.IsLeader(sc, WorkerId);
            ShortLine(sc, Card, "QuickTitle", !string.IsNullOrEmpty(WorkerId) ? e.GetString("name", "") : $"{sc.ProductName("desk")}  /  {desk.ToUpper()}", 15, 30, leadBadge ? 181 : 286, 30, 20, TextPri);
            if (leadBadge) PoliciesPanel.Badge(sc, Card, "QuickLeadBadge", 198, 35, 104);
            Command(sc, Card, "QuickClose", "×", () => Close(sc), 314, 9, 44);
            if (!string.IsNullOrEmpty(WorkerId))
            {
                DrawWorker(sc, desk, e);
            }
            else
            {
                DrawDesk(sc, desk, who, e);
                if (!string.IsNullOrEmpty(hint))
                    ShortLine(sc, Card, "QuickMentorHint", hint, 14, 445 + (hasPc ? 48 : 0), 346, 22, 13, Emerald);
            }
            if (!string.IsNullOrEmpty(Feedback))
                ShortLine(sc, Card, "QuickFeedback", Feedback, 14, 421 + (!string.IsNullOrEmpty(WorkerId) ? 56 : 0), 346, 22, 13, Amber);
            SyncCallout(sc);
        }

        private void DrawDesk(Menu080 sc, string desk, string who, Dictionary<string, object> e)
        {
            var data = sc.Data();
            var items = data.GetDict("items");
            var deskItem = items.GetDict(desk);
            var bookings = HybridDesk.Bookings(data, desk);
            var occupant = e.Count > 0 ? e.GetString("name", "") : sc.Tx("Şu an boş", "Available now");
            var deskWorker = deskItem.GetString("worker", "");
            var timetable = !string.IsNullOrEmpty(deskWorker)
                ? sc.Tx("Sabit", "Dedicated")
                : string.Format(sc.Tx("Hibrit: {0}/10", "Shared: {0}/10"), bookings.Count);
            ShortLine(sc, Card, "QuickStatus", $"{occupant}   ·   {timetable}", 15, 64, 345, 25, 15, Aqua);

            var m = WorkstationConditions.Measure(sc.Sim.State, desk);
            var complaint = m.GetString("complaint", "");
            ShortLine(sc, Card, "QuickEnvironment", HrUi.Status(complaint), 161, 33, 146, 28, 15, !string.IsNullOrEmpty(complaint) ? MenuStyle071.Gold : Aqua);

            var air = WorkstationConditions.Exposure(sc.Sim.State);
            var airOpen = air.GetBool("open", false);
            if (airOpen)
            {
                Command(sc, Card, "QuickBuildRoom", DisplayText.L("B → Duvar ör"), () => sc.ManagementMenu.Place(sc, "room", 0), 185, 376, 175, true);
                ShortLine(sc, Card, "QuickExposure", FormatPercentD(DisplayText.L("Etkilenen kişi %d"), air.GetDict("affected").Count), 133, 6, 171, 25, 14, MenuStyle071.Gold);
            }

            var metrics = new (string Label, string Val)[]
            {
                (sc.Tx("Masa konforu", "Desk comfort"), $"×{m.GetDouble("desk_comfort", 1.0):F2}"),
                (sc.Tx("Masa + sandalye", "Desk + chair"), $"{deskItem.GetInt("tier", 0) + 1}/3"),
                (sc.Tx("PC hızı", "PC speed"), $"×{m.GetDouble("pc_speed", 1.0):F2}"),
                (sc.Tx("Monitör odağı", "Monitor focus"), $"×{m.GetDouble("monitor_focus", 1.0):F2}"),
                (sc.Tx("Gürültü", "Noise"), $"{Mathf.RoundToInt(100f * (float)m.GetDouble("noise", 0.0))}%"),
                (sc.Tx("İklim", "Climate"), $"{m.GetDouble("climate", 22.0):F1} °C"),
                (sc.Tx("Kahve erişimi", "Coffee access"), m.GetBool("coffee_access", false) ? sc.Tx("Var", "Yes") : sc.Tx("Yok", "No")),
                (sc.Tx("Bitki ve ışık", "Plants & light"), $"×{m.GetDouble("plant_lighting", 1.0):F2}"),
            };
            for (var i = 0; i < metrics.Length; i++)
            {
                var col = i % 2;
                ShortLine(sc, Card, $"QuickCondition{i}", $"{metrics[i].Label}  {metrics[i].Val}", 15 + col * 177, 90 + (i / 2) * 21, 175, 22, 14);
            }

            var f = FitInfo(sc, e, desk);
            EquipmentBlock(sc, f, 175, string.Format(sc.Tx("Net hız ×{0:F2}", "Net speed ×{0:F2}"), m.GetDouble("net_speed", 1.0)));

            if (m.GetBool("meeting_access", false) && string.IsNullOrEmpty(Feedback))
                ShortLine(sc, Card, "QuickMeeting", MeetingLine(sc, true), 14, 421, 346, 22, 13, Emerald);

            var empIds = new List<string> { "" };
            var empLabels = new List<string> { sc.Tx("Atamayı kaldır", "Unassign") };
            var selEmpIdx = 0;
            foreach (var employee in sc.Sim.Employees())
            {
                if (employee == null || employee.Count == 0) continue;
                var eid = employee.GetString("id", "");
                empIds.Add(eid);
                empLabels.Add(employee.GetString("name", ""));
                if (eid == deskWorker) selEmpIdx = empIds.Count - 1;
            }
            var selected = Picker(Card, "QuickEmployeePicker", empLabels, 13, 238, 218);
            selected.SetValueWithoutNotify(selEmpIdx);
            selected.RefreshShownValue();

            var hasComputer = StudioLayout.Computer(data, desk).Count > 0;
            var assignBtn = Command(sc, Card, "QuickAssign", sc.Tx("Ata", "Assign"), () =>
            {
                var idx = Mathf.Clamp(selected.value, 0, empIds.Count - 1);
                Assign(sc, desk, empIds[idx]);
            }, 238, 238, 122, true);
            assignBtn.interactable = empIds.Count >= 2 && hasComputer && bookings.Count == 0;

            var founderBtn = Command(sc, Card, "QuickFounder", sc.Tx("Kurucu çalışsın", "Founder works"), () => FounderWork(sc, desk), 13, 284, 347);
            founderBtn.interactable = hasComputer && OfficeClock.FounderStationFree(sc.Sim.State, desk) && !sc.SceneWork && !sc.Working;

            Command(sc, Card, "QuickMove", sc.Tx("Taşı", "Move"), () => EditStation(sc, desk, "move"), 13, 330, 111);
            var copyBtn = Command(sc, Card, "QuickCopy", sc.Tx("Kopyala", "Copy"), () => EditStation(sc, desk, "copy"), 131, 330, 111);
            copyBtn.interactable = hasComputer;
            var depotBtn = Command(sc, Card, "QuickDepot", sc.Tx("Depoya al", "Store"), () => EditStation(sc, desk, "store"), 249, 330, 111);
            depotBtn.interactable = !StudioLayout.Owned(desk);

            var level = deskItem.GetInt("tier", 0);
            var upgrade = new Dictionary<string, object> { ["op"] = "upgrade_desk", ["id"] = desk };
            var reason = sc.Sim.StudioReason(upgrade);
            var cost = sc.Sim.StudioAmount(upgrade);
            var label = level == 2
                ? sc.Tx("En yüksek seviye", "Maximum tier")
                : $"{sc.Tx("İstasyonu yükselt", "Upgrade station")} · ${cost}";
            var upgradeBtn = Command(sc, Card, "QuickDeskUpgrade", label, () => UpgradeDesk(sc, desk, level), 13, 376, airOpen ? 165 : 347, string.IsNullOrEmpty(reason));
            upgradeBtn.interactable = string.IsNullOrEmpty(reason);

            var pcId = DeskPcId(data, desk);
            if (!string.IsNullOrEmpty(pcId))
            {
                var pq = EquipmentMaintenance.Quote(sc.Sim.State, pcId);
                var pcol = MaintenancePanel.StatusColor(pq.GetString("status", "good"));
                var statusTxt = string.Format(sc.Tx("PC {0}% · {1}", "PC {0}% · {1}"),
                    Mathf.RoundToInt((float)pq.GetDouble("condition", 100.0)),
                    MaintenancePanel.StatusLabel(sc, pq.GetString("status", "good")));
                ShortLine(sc, Card, "QuickMaintenanceStatus", statusTxt, 15, 451, 197, 24, 14, pcol);

                var mAct = pq.GetString("action", "none");
                var mCost = pq.GetInt("cost", 0);
                var mCan = pq.GetBool("can_act", false);
                var mTxt = mAct == "repair"
                    ? string.Format(sc.Tx("Tamir · ${0}", "Repair · ${0}"), mCost)
                    : (mAct == "service" ? string.Format(sc.Tx("Bakım · ${0}", "Service · ${0}"), mCost) : sc.Tx("İyi", "Good"));
                var mb = Command(sc, Card, "QuickMaintenanceBtn", mTxt, () => RunMaintenance(sc, pcId), 216, 445, 144, mCan && mAct != "none");
                mb.GetComponent<RectTransform>().sizeDelta = new Vector2(144f, 36f);
                mb.interactable = mCan;
            }
        }

        public void UpgradeDesk(Menu080 sc, string desk, int quotedTier)
        {
            var item = sc.Data().GetDict("items").GetDict(desk);
            if (item.GetString("kind", "") != "desk" || item.GetInt("tier", 0) != quotedTier) return;
            var action = new Dictionary<string, object> { ["op"] = "upgrade_desk", ["id"] = desk };
            var why = sc.Sim.StudioReason(action);
            if (string.IsNullOrEmpty(why) && sc.Sim.StudioAction(action))
                Feedback = string.Format(sc.Tx("Masa ve sandalye: seviye {0}", "Desk and chair: tier {0}"), quotedTier + 2);
            else
                Feedback = sc.TextReason(why);
            sc.Refresh();
        }

        public void FounderWork(Menu080 sc, string desk)
        {
            if (!OfficeClock.FounderStationFree(sc.Sim.State, desk)) return;
            Clear();
            sc.StartSceneWork(desk);
        }

        public void Assign(Menu080 sc, string desk, string who)
        {
            if (!string.IsNullOrEmpty(who) && sc.FounderUsingDesk(desk))
            {
                Feedback = sc.Tx("Kurucu bu istasyonu kullanıyor.", "The founder is using this station.");
                sc.Refresh();
                return;
            }
            var curWorker = sc.Data().GetDict("items").GetDict(desk).GetString("worker", "");
            if (!string.IsNullOrEmpty(who) && !string.IsNullOrEmpty(curWorker) && curWorker != who)
            {
                Feedback = sc.Tx("Önce mevcut atamayı kaldır.", "Clear the current assignment first.");
                sc.Refresh();
                return;
            }
            var act = new Dictionary<string, object> { ["op"] = "assign", ["id"] = desk, ["worker"] = who };
            var why = sc.Sim.StudioReason(act);
            if (string.IsNullOrEmpty(why) && sc.Sim.StudioAction(act))
                Feedback = sc.Tx("Atama güncellendi.", "Assignment updated.");
            else
                Feedback = why == "same" ? sc.Tx("Bu atama zaten kayıtlı.", "This assignment is already saved.") : sc.TextReason(why);
            sc.Refresh();
        }

        private void DrawWorker(Menu080 sc, string desk, Dictionary<string, object> e)
        {
            var i = WorkerIndex(sc, WorkerId);
            var state = i >= 0 ? sc.OfficeHudRef.StateLabel(sc, sc.OfficeHudRef.WorkerState(sc, i)) : "";
            ShortLine(sc, Card, "QuickStatus", $"{state}   ·   {(string.IsNullOrEmpty(desk) ? sc.Tx("Etkin masa yok", "No active station") : desk.ToUpper())}", 15, 62, 345, 22, 15, Aqua);
            var info = HrUi.Effects(sc, i);
            ShortLine(sc, Card, "QuickTrait", info.Title, 15, 84, 344, 22, 15, MenuStyle071.Lime);
            ShortLine(sc, Card, "QuickEffect", info.Detail, 15, 106, 344, 21, 14, info.Warning ? MenuStyle071.Gold : MenuStyle071.Ink);
            if (!string.IsNullOrEmpty(info.Link))
                ShortLine(sc, Card, "QuickMentoring", info.Link, 15, 127, 344, 21, 14, Aqua);

            string[] keys = { "energy", "hunger", "motivation", "comfort", "stress" };
            string[] labels = { sc.Tx("Enerji", "Energy"), sc.Tx("Açlık", "Hunger"), sc.Tx("Motivasyon", "Motivation"), sc.Tx("Konfor", "Comfort"), sc.Tx("Stres", "Stress") };
            for (var n = 0; n < keys.Length; n++)
            {
                var y = 149 + n * 21;
                var key = keys[n];
                ShortLine(sc, Card, "QuickNeedLabel" + key, labels[n], 15, y, 118, 20, 14);
                var track = UiHelpers.CreatePanel("Track_" + key, Card, new Color(1f, 1f, 1f, 0.12f));
                track.GetComponent<Image>().raycastTarget = false;
                MenuStyle071.Place(track, 139, y + 8, 169, 4);
                var fill = UiHelpers.CreatePanel("Fill_" + key, track, key == "hunger" || key == "stress" ? Amber : Ice);
                fill.GetComponent<Image>().raycastTarget = false;
                MenuStyle071.Place(fill, 0, 0, 0, 4);
                var val = ShortLine(sc, Card, "QuickNeedValue" + key, "", 314, y, 43, 20, 14);
                val.alignment = TextAlignmentOptions.Right;
                NeedsRows[key] = (fill, val);
            }
            UpdateNeeds(sc, i);

            var f = FitInfo(sc, e, desk);
            var empRoleLine = $"{HrUi.Rank(sc, StaffExpectations.Level(e))} · ${e.GetInt("wage", 0)}{sc.Tx("/gün", "/day")}";
            EquipmentBlock(sc, f, 254, empRoleLine);

            ShortLine(sc, Card, "QuickPriorityLabel", sc.Tx("Öncelik", "Priority"), 15, 321, 101, 25, 15);
            var dutyNames = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["auto"] = sc.Tx("Otomatik", "Automatic"),
                ["support_first"] = sc.Tx("Önce destek", "Support first"),
                ["project_first"] = sc.Tx("Önce proje", "Project first"),
                ["support"] = sc.Tx("Yalnız destek", "Support only"),
                ["project"] = sc.Tx("Yalnız proje", "Project only"),
                ["off"] = sc.Tx("Beklemede", "Stand by"),
            };
            var dutyOptions = new List<string>(OfficeCrew.Duties.Length);
            foreach (var duty in OfficeCrew.Duties)
                dutyOptions.Add(dutyNames.TryGetValue(duty, out var dn) ? dn : duty);
            var priority = Picker(Card, "QuickPriority", dutyOptions, 116, 318, 242);
            var curDutyIdx = Mathf.Max(0, Array.IndexOf(OfficeCrew.Duties, sc.Crew != null ? sc.Crew.DutyFor(i) : "auto"));
            priority.SetValueWithoutNotify(curDutyIdx);
            priority.RefreshShownValue();
            var empId = e.GetString("id", "");
            priority.onValueChanged.AddListener(idx =>
            {
                if (sc.Crew != null && idx >= 0 && idx < OfficeCrew.Duties.Length)
                {
                    sc.Crew.SetDuty(sc.Sim, empId, OfficeCrew.Duties[idx]);
                    sc.Refresh();
                }
            });

            var deskIds = new List<string> { "" };
            var deskLabels = new List<string> { sc.Tx("Bir masa seç", "Choose station") };
            var selDeskIdx = 0;
            var data = sc.Data();
            foreach (var kv in data.GetDict("items"))
            {
                if (kv.Value is not Dictionary<string, object> item) continue;
                if (item.GetString("kind", "") != "desk" || StudioLayout.Computer(data, kv.Key).Count == 0) continue;
                deskIds.Add(kv.Key);
                deskLabels.Add(kv.Key.ToUpper());
                if (desk == kv.Key) selDeskIdx = deskIds.Count - 1;
            }
            var pick = Picker(Card, "QuickDeskPicker", deskLabels, 13, 363, 218);
            pick.SetValueWithoutNotify(selDeskIdx);
            pick.RefreshShownValue();

            var assignBtn = Command(sc, Card, "QuickAssign", sc.Tx("Atama yap", "Assign"), () =>
            {
                if (pick.value > 0 && pick.value < deskIds.Count)
                    Assign(sc, deskIds[pick.value], empId);
            }, 238, 363, 122, true);
            assignBtn.interactable = pick.value > 0;
            pick.onValueChanged.AddListener(idx => assignBtn.interactable = idx > 0);

            if (!string.IsNullOrEmpty(desk) && string.IsNullOrEmpty(Feedback))
                Command(sc, Card, "QuickStation", sc.Tx("İstasyonu incele", "Inspect workstation"), () => OpenStation(sc, desk), 13, 408, 347);
        }

        public void EditStation(Menu080 sc, string desk, string mode)
        {
            Clear();
            if (!sc.Building) sc.ToggleBuild();
            sc.SelectedItem = desk;
            switch (mode)
            {
                case "move":
                    sc.MoveItem();
                    break;
                case "copy":
                    sc.Station.CopyStation(sc, desk);
                    break;
                case "store":
                    sc.ChooseTool("select");
                    sc.QueueStore();
                    break;
                default:
                    sc.Refresh();
                    break;
            }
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
            SyncCallout(sc);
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
                foreach (var dd in Card.GetComponentsInChildren<TMP_Dropdown>(true))
                {
                    if (dd != null && dd.IsExpanded) return;
                }
                if (CardStamp != InfoStamp(sc, desk, who)) { sc.Refresh(); return; }
                UpdateNeeds(sc, WorkerIndex(sc, WorkerId));
            }
        }
    }
}
