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
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.UI
{
    /// <summary>
    /// Live office HUD capsule, clock, speed selector, dock bar, emergency strip,
    /// active job pill/pop-up, night report card, and founder onboarding guide.
    /// Translated from scripts/ui/office_hud.gd.
    /// </summary>
    public class OfficeHud
    {
        public static readonly Color Glass = MenuStyle071.Hex("#FFFFFFF2");
        public static readonly Color GlassSheet = MenuStyle071.Hex("#FAFBFCF7");
        public static readonly Color GlassSoft = MenuStyle071.Hex("#FFFFFF");
        public static readonly Color WorkInset = MenuStyle071.Hex("#E9ECF2");
        public static readonly Color Border = MenuStyle071.Hex("#DDE2EA");
        public static readonly Color Hairline = MenuStyle071.Hex("#D3D9E3");
        public static readonly Color Lip = MenuStyle071.Hex("#D3D9E3");
        public static readonly Color Head = MenuStyle071.Hex("#2F6FD0");
        public static readonly Color HeadLip = MenuStyle071.Hex("#2A5FB5");
        public static readonly Color OnPrimary = MenuStyle071.Hex("#F1F5F9");
        public static readonly Color TextPri = MenuStyle071.Hex("#1F2430");
        public static readonly Color TextSec = MenuStyle071.Hex("#414A5C");
        public static readonly Color Emerald = MenuStyle071.Hex("#14532D");
        public static readonly Color Amber = MenuStyle071.Hex("#78350F");
        public static readonly Color Coral = MenuStyle071.Hex("#881337");
        public static readonly Color Ice = MenuStyle071.Hex("#2F6FD0");
        public static readonly Color DarkInk = MenuStyle071.Hex("#1F2430");
        public static readonly Color OkBg = MenuStyle071.Hex("#CBE3D4");
        public static readonly Color OkEdge = MenuStyle071.Hex("#96C2A7");
        public static readonly Color OkInk = MenuStyle071.Hex("#14532D");
        public static readonly Color WarnBg = MenuStyle071.Hex("#E8DEC1");
        public static readonly Color WarnEdge = MenuStyle071.Hex("#CBB985");
        public static readonly Color WarnInk = MenuStyle071.Hex("#78350F");
        public static readonly Color ErrBg = MenuStyle071.Hex("#EBD2D2");
        public static readonly Color ErrEdge = MenuStyle071.Hex("#D1A1A1");
        public static readonly Color ErrInk = MenuStyle071.Hex("#881337");
        public static readonly Color Danger = MenuStyle071.Hex("#9F2A3B");
        public static readonly Color Track = MenuStyle071.Hex("#E1E5EC");
        public static readonly Color Fill = MenuStyle071.Hex("#2F6FD0");

        private static readonly Regex MarkerD = new Regex("%d", RegexOptions.Compiled);

        [NonSerialized] public RectTransform CloudInspector;
        public int LastThermalMinute = -1;
        public int StampedDay = -1;
        [NonSerialized] public TextMeshProUGUI CalendarStamp;
        [NonSerialized] public TextMeshProUGUI Watch;
        [NonSerialized] public TextMeshProUGUI Balance;
        [NonSerialized] public RectTransform Bar;
        [NonSerialized] public RectTransform PillBar;
        [NonSerialized] public TextMeshProUGUI PillRatio;
        [NonSerialized] public Image PillDot;
        public bool JobPopupOpen = false;
        public bool JobPopupPinned = false;
        public bool JobPopupFocusPending = false;
        [NonSerialized] public TextMeshProUGUI Detail;
        [NonSerialized] public TextMeshProUGUI Estimate;
        [NonSerialized] public TextMeshProUGUI Deadline;
        [NonSerialized] public TextMeshProUGUI Ratio;
        [NonSerialized] public NotificationCenter Notifications = new NotificationCenter();
        [NonSerialized] private LiveFeedback _wiredFeedback;

        public bool NotificationsOpened
        {
            get => Notifications.Opened;
            set => Notifications.Opened = value;
        }

        public void ToggleNotifications(Menu080 sc) => Notifications.Toggle(sc);
        public void DrawDrawer(Menu080 sc) => Notifications.DrawDrawer(sc);

        public void BindLiveFeedback(LiveFeedback fb)
        {
            if (fb == null || _wiredFeedback == fb) return;
            if (_wiredFeedback != null) _wiredFeedback.onShowEnvironment -= ShowEnvironment;
            _wiredFeedback = fb;
            fb.onShowEnvironment += ShowEnvironment;
        }

        private static string FormatPercentD(string fmt, params int[] args)
        {
            if (string.IsNullOrEmpty(fmt)) return "";
            int idx = 0;
            return MarkerD.Replace(fmt, _ => idx < args.Length ? args[idx++].ToString() : "0");
        }

        public static RectTransform GlassPanel(Transform parent, float x, float y, float w, float h, Color fill, Color border, string name = "GlassPanel")
        {
            var rt = UiHelpers.CreatePanel(name, parent, fill);
            MenuStyle071.Place(rt, x, y, w, h);
            if (w >= 24f && h >= 24f) MenuStyle071.ApplyRounded(rt.GetComponent<Image>());
            if (border.a > 0f)
            {
                var outline = rt.gameObject.AddComponent<Outline>();
                outline.effectColor = border;
                outline.effectDistance = new Vector2(1f, -1f);
            }
            return rt;
        }

        public void ShowEnvironment(Dictionary<string, object> air, int _day, bool relief)
        {
            Notifications.Air = air ?? new Dictionary<string, object>();
            Notifications.AllClear = relief;
        }

        public void ToggleJobPopup(Menu080 sc)
        {
            if (sc.Stage == "company")
            {
                JobPopupOpen = false;
                sc.Nav("play");
            }
            JobPopupOpen = !JobPopupOpen;
            if (JobPopupOpen) JobPopupFocusPending = true;
            else
            {
                JobPopupPinned = false;
                JobPopupFocusPending = false;
            }
            sc.Refresh();
        }

        public void ToggleJobPin(Menu080 sc)
        {
            JobPopupPinned = !JobPopupPinned;
            if (JobPopupPinned) JobPopupOpen = true;
            sc.Refresh();
        }

        public void CloseJobPopup(Menu080 sc)
        {
            JobPopupOpen = false;
            JobPopupPinned = false;
            JobPopupFocusPending = false;
            sc.Refresh();
        }

        public void LegacyTop(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            BindLiveFeedback(sc.LiveFeedbackRef);
            var top = GlassPanel(sc.Paper, 20, 12, 493, 48, Glass, Lip, "LegacyTop");
            sc.Put($"${sc.Sim.Cash}", 14, 4, 115, 40, 22, Emerald, top);
            var time = $"{sc.Tx("GÜN", "DAY")} {sc.Sim.Day:D2}";
            if (sc.Sim.Phase <= 2) time += $"  ·  {sc.Sim.Time} h";
            else if (sc.Sim.Continued.Count > 0) time = $"{sc.Tx("DÖNEM", "PERIOD")} {sc.Sim.Continued.GetInt("period", 0) + 1}";
            sc.Put(time, 131, 4, 120, 40, 14, Amber, top);
            var copy = sc.BridgeStageCopy();
            var stageLabel = sc.Put(copy.title, 258, 4, 225, 40, 14, TextSec, top);
            if (stageLabel != null) stageLabel.overflowMode = TextOverflowModes.Ellipsis;
        }

        /// <summary>Top edge of the free area below the info strip, and bottom edge above the toolbar.</summary>
        public const float StripBottom = 46f;
        public const float DockTop = 654f;
        private const float DockHeight = 58f;
        private static readonly Color Good = MenuStyle071.Hex("#227A46");

        private static void Divider(Transform bar, float x, float y, float h)
        {
            var line = UiHelpers.CreatePanel("Divider", bar, Hairline);
            line.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(line, x, y, 1, h);
        }

        /// <summary>A bar floating over the office. Drawn at final size, so the density pass skips it.</summary>
        private static RectTransform FloatingBar(Menu080 sc, string name, float x, float y, float w, float h)
        {
            var bar = GlassPanel(sc.Paper, x, y, w, h, MenuStyle071.Hex("#FFFFFFFA"), Hairline, name);
            var shadow = bar.gameObject.AddComponent<Shadow>();
            shadow.effectColor = MenuStyle071.Hex("#1F243026");
            shadow.effectDistance = new Vector2(0f, -2f);
            UiDensity.Keep(bar);
            return bar;
        }

        public void Top(Menu080 sc)
        {
            BindLiveFeedback(sc.LiveFeedbackRef);
            CloudInspector = null;
            LastThermalMinute = -1;
            Bar = null;
            PillBar = null;
            PillRatio = null;
            PillDot = null;
            var d = sc.Sim.Office;
            var board = sc.ManagementMenu;
            var strip = FloatingBar(sc, "OfficeStrip", 12, 8, 1256, StripBottom - 8f);

            // Cash and today's result
            MenuStyle071.Icon(strip, "finance", 12, 9, 20);
            Balance = board.BoardLine(sc, strip, "Balance", $"${sc.Sim.Cash}", 38, 5, 92, 28, 19, sc.Sim.Cash >= 0 ? Emerald : Coral);
            Balance.alignment = TextAlignmentOptions.MidlineLeft;
            var net = FinanceSummary.Day(sc.Sim.State, false).GetInt("net", 0);
            var today = board.BoardLine(sc, strip, "DailyNet", $"{sc.Tx("Bugün", "Today")} {FinancePanel.SignedCash(net)}", 134, 5, 118, 28, 14, net >= 0 ? Good : Coral);
            today.alignment = TextAlignmentOptions.MidlineLeft;
            Divider(strip, 260, 9, 20);

            // Trust
            var trust = Mathf.Clamp(sc.Sim.Trust, 0, 100);
            var trustColor = trust >= 70 ? Good : (trust >= 40 ? MenuStyle071.Hex("#B47A16") : Danger);
            board.BoardLine(sc, strip, "TrustCaption", sc.Tx("Güven", "Trust"), 272, 5, 48, 28, 14, TextSec).alignment = TextAlignmentOptions.MidlineLeft;
            var trustTrack = UiHelpers.CreatePanel("TrustTrack", strip, Track);
            MenuStyle071.Place(trustTrack, 324, 16, 78, 6);
            MenuStyle071.Place(UiHelpers.CreatePanel("TrustFill", trustTrack, trustColor), 0, 0, 78f * (trust / 100f), 6);
            board.BoardLine(sc, strip, "TrustValue", sc.Tx($"%{trust}", $"{trust}%"), 410, 5, 46, 28, 14, TextPri).alignment = TextAlignmentOptions.MidlineLeft;
            Divider(strip, 464, 9, 20);

            DrawActiveJobPill(sc, strip);
            Divider(strip, 796, 9, 20);

            // Date and clock
            MenuStyle071.Icon(strip, "calendar", 808, 10, 18);
            CalendarStamp = board.BoardLine(sc, strip, "OfficeCalendarDate", "", 832, 5, 132, 28, 14, TextSec);
            CalendarStamp.alignment = TextAlignmentOptions.MidlineLeft;
            StampedDay = -1;
            Watch = board.BoardLine(sc, strip, "OfficeTime", "", 970, 5, 124, 28, 17, TextPri);
            Watch.alignment = TextAlignmentOptions.MidlineLeft;
            Divider(strip, 1098, 9, 20);

            // Speed
            var waitingNight = d.ContainsKey("night") && OfficeClock.NightInfo(sc.Sim.State).GetBool("waiting", false);
            var paused = sc.Building || sc.Stage == "company" || sc.Sim.Phase == 4 || waitingNight;
            for (var i = 0; i < OfficeClock.Speeds.Count; i++)
            {
                var value = OfficeClock.Speeds[i];
                var active = d.GetInt("speed", 1) == value;
                var btn = sc.Btn($"Speed{value}", value == 0 ? "" : $"{value}×", () => sc.SetSpeed(value), 1104 + 30 * i, 5, 28, 28, active, strip);
                btn.interactable = !paused;
                MenuStyle071.ApplyButtonColors(
                    btn,
                    active ? Head : Color.clear,
                    active ? MenuStyle071.Hex("#3D7FE0") : MenuStyle071.Hex("#1F243014"),
                    active ? MenuStyle071.Hex("#24549F") : MenuStyle071.Hex("#1F243024"),
                    active ? MenuStyle071.Hex("#94A3B880") : Color.clear,
                    Color.clear,
                    active ? OnPrimary : TextPri,
                    active ? TextPri : MenuStyle071.Hex("#566177"),
                    14,
                    false);
                if (value == 0)
                    MenuStyle071.Icon(btn.transform, "pause", 6, 6, 16, !active || paused);
                board.AttachTooltip(btn.gameObject, sc, value == 0 ? sc.Tx("Duraklat [Boşluk]", "Pause [Space]") : string.Format(sc.Tx("Hız {0}× [{1}]", "Speed {0}× [{1}]"), value, i));
            }

            if (!string.IsNullOrEmpty(sc.Toast) && !Notifications.Opened && sc.Stage == "play")
            {
                var msg = GlassPanel(sc.Paper, 390, JobPopupOpen || JobPopupPinned ? 246 : 70, 500, 34, OkBg, OkEdge, "OfficeToastWrap");
                var tl = board.BoardLine(sc, msg, "OfficeToast", sc.Toast, 14, 4, 472, 26, 15, Emerald);
                tl.alignment = TextAlignmentOptions.Center;
            }
            UpdateValues(sc);
        }

        public void Alerts(Menu080 sc)
        {
            BindLiveFeedback(sc.LiveFeedbackRef);
            if (sc.Building || !string.IsNullOrEmpty(sc.ConfirmAction)) return;
            if (sc.Sim.Phase > 9) return;
            var crisis = CrisisDirector.Snapshot(sc.Sim.State);
            var snap = InsolvencyTracker.Snapshot(sc.Sim.State);
            var hasCrisis = crisis.GetBool("has_active", false);
            var distress = snap.GetBool("active", false) && !snap.GetBool("bankrupt", false);
            if (!hasCrisis && !distress) return;

            var both = hasCrisis && distress;
            var crisisW = both ? 420 : 480;
            var insolvW = both ? 478 : 480;
            var stripW = both ? crisisW + 8 + insolvW : insolvW;
            var stripX = 1260 - stripW;
            var strip = new GameObject("EmergencyStrip", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(sc.Paper, false);
            MenuStyle071.Place(strip, stripX, 64, stripW, 30);

            if (hasCrisis) CrisisBanner.DrawHud(sc, strip, crisisW, crisis.GetDict("active"));
            if (!distress) return;

            var stage = snap.GetString("stage", "yellow");
            var accent = (stage == "yellow" || stage == "orange") ? Amber : Coral;
            var text = stage switch
            {
                "yellow" => string.Format(sc.Tx("Sarı Alarm · Likidite Uyarısı · Gün {0}/{1}", "Yellow Alert · Liquidity Warning · Day {0}/{1}"), snap.GetInt("days_in_distress", 0), snap.GetInt("max_days", 25)),
                "orange" => string.Format(sc.Tx("Turuncu Alarm · Konkordato · Gün {0}/{1}", "Orange Alert · Insolvency Watch · Day {0}/{1}"), snap.GetInt("days_in_distress", 0), snap.GetInt("max_days", 25)),
                _ => string.Format(sc.Tx("Kırmızı Alarm · Son {0} İş Günü", "Red Alert · Final {0} Business Days"), Mathf.Max(1, snap.GetInt("days_remaining", 1))),
            };
            if (snap.GetList("warned_names").Count > 0) text += " · " + sc.Tx("İstifa Eşiğinde", "Resignation Risk");
            var btn = sc.Btn("InsolvencyHUDWarning", text, () => sc.ManagementMenu.OpenRoute(sc, "finance"), both ? crisisW + 8 : 0, 0, insolvW, 30, false, strip);
            CrisisBanner.StyleEmergencyPill(btn, accent, 30f, insolvW);
        }

        /// <summary>Icon toolbar at the bottom: company sections, office tools, menu and notifications.</summary>
        public void Dock(Menu080 sc)
        {
            void Tool(Action action)
            {
                if (sc.Stage == "company") sc.Nav("play");
                action();
            }

            var items = new List<(string Id, string Label, string Hint, string Icon, bool Active, int Count, Action Run)>();
            foreach (var dept in sc.ManagementMenu.DockSections(sc))
                items.Add((dept.Id, dept.Label, dept.Hint, dept.Icon, dept.Active, dept.Count, dept.Open));
            var sections = items.Count;
            items.Add(("BuildHUD", sc.Tx("İnşa", "Build"), DisplayText.L("İnşa [B]"), "hammer", false, 0, () => Tool(sc.ToggleBuild)));
            items.Add(("CameraHUD", sc.Tx("Kamera", "Camera"), DisplayText.L("Kamera [V]"), "camera", sc.Walk, 0, () => Tool(sc.ToggleStudioCam)));
            var (wallText, wallTextEn) = WallView.Mode switch
            {
                WallMode.Up => ("hepsi açık", "all standing"),
                WallMode.Down => ("hepsi alçak", "all lowered"),
                _ => ("öndekiler alçak", "front lowered"),
            };
            items.Add(("WallsHUD", sc.Tx("Duvar", "Walls"), sc.Tx($"Duvar görünümü: {wallText} [T]", $"Wall view: {wallTextEn} [T]"), "walls", WallView.Mode != WallMode.Cutaway, 0, () => Tool(sc.CycleWalls)));
            items.Add(("HeatmapBtn", sc.Tx("Isı", "Heat"), DisplayText.L("Isı/Gürültü [H]"), "heatmap", sc.HeatmapEnabled, 0, () => Tool(sc.ToggleHeatmap)));
            var tools = items.Count;
            items.Add(("Pause", sc.Tx("Menü", "Menu"), sc.Tx("Ayarlar / Kayıt [Esc]", "Settings / Save [Esc]"), "settings", false, 0, () => sc.Nav("pause")));

            const float itemW = 66f, gap = 4f, split = 13f, pad = 7f;
            var width = pad * 2f + (items.Count + 1) * (itemW + gap) - gap + split * 2f;
            var bar = FloatingBar(sc, "OfficeDock", Mathf.Round((1280f - width) * 0.5f), DockTop, width, DockHeight);
            var x = pad;
            for (var i = 0; i < items.Count; i++)
            {
                if (i == sections || i == tools)
                {
                    Divider(bar, x + split * 0.5f - gap * 0.5f, 12, DockHeight - 24f);
                    x += split;
                }
                var item = items[i];
                DockButton(sc, bar, item.Id, item.Label, item.Hint, item.Icon, x, item.Active, item.Count, item.Run);
                x += itemW + gap;
            }
            Notifications.Draw(sc);
        }

        /// <summary>One toolbar button: icon above a short caption, with an optional count in the corner.</summary>
        public static Button DockButton(Menu080 sc, RectTransform bar, string id, string label, string hint, string icon, float x, bool active, int count, Action run)
        {
            const int w = 66, h = 48;
            var b = sc.Btn(id, label, run, Mathf.RoundToInt(x), 5, w, h, active, bar);
            MenuStyle071.ApplyButtonColors(
                b,
                active ? Head : Color.clear,
                active ? MenuStyle071.Hex("#3D7FE0") : MenuStyle071.Hex("#2F6FD01F"),
                active ? MenuStyle071.Hex("#24549F") : MenuStyle071.Hex("#2F6FD038"),
                Color.clear,
                Color.clear,
                active ? OnPrimary : TextPri,
                MenuStyle071.Hex("#566177"),
                13,
                false);
            var caption = b.GetComponentInChildren<TextMeshProUGUI>();
            if (caption != null)
            {
                caption.alignment = TextAlignmentOptions.Center;
                caption.textWrappingMode = TextWrappingModes.NoWrap;
                caption.rectTransform.offsetMin = new Vector2(1f, 1f);
                caption.rectTransform.offsetMax = new Vector2(-1f, -29f);
            }
            MenuStyle071.Icon(b.transform, icon, (w - 24) * 0.5f, 4, 24, !active);
            if (count > 0) CountBadge(b.transform, w - 25, 2, count);
            sc.ManagementMenu.AttachTooltip(b.gameObject, sc, hint);
            return b;
        }

        public static void CountBadge(Transform parent, float x, float y, int count)
        {
            var badge = UiHelpers.CreatePanel("Badge", parent, MenuStyle071.Hex("#D9480F"));
            badge.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.ApplyRounded(badge.GetComponent<Image>());
            MenuStyle071.Place(badge, x, y, 22, 17);
            var num = MenuStyle071.Label(badge, count < 100 ? count.ToString() : "99+", 12, Color.white);
            num.alignment = TextAlignmentOptions.Center;
            num.textWrappingMode = TextWrappingModes.NoWrap;
            MenuStyle071.Place(num.rectTransform, 0, 0, 22, 17);
        }

        public void UpdateValues(Menu080 sc)
        {
            if (Watch == null) return;
            var d = sc.Sim.Office;
            var minVal = Mathf.FloorToInt((float)d.GetDouble("minute", 540.0));
            var t = ((minVal % 1440) + 1440) % 1440;
            var day = d.GetInt("day", 1) + Mathf.FloorToInt(minVal / 1440f);
            if (LastThermalMinute != t && CloudInspector != null)
            {
                LastThermalMinute = t;
                var live = CloudDatacenter.Snapshot(sc.Sim.State);
                var item = sc.Sim.Studio.GetDict("items").GetDict(sc.InspectedFixture);
                live = CloudDatacenter.EquipmentReading(sc.Sim.Studio, live, item);
                var officeLbl = CloudInspector.Find("CloudInspectOffice")?.GetComponent<TextMeshProUGUI>();
                if (officeLbl != null) officeLbl.text = DatacenterPanel.Summary(WorkstationConditions.Exposure(sc.Sim.State));
                var reading = CloudInspector.Find("CloudInspectTemperature")?.GetComponent<TextMeshProUGUI>();
                if (reading != null)
                {
                    reading.text = $"{live.GetDouble("temperature", 22.0):F2} °C · {DatacenterPanel.Thermal(live.GetString("zone", "ok"))}";
                    reading.color = DatacenterPanel.Ink(live.GetString("zone", "ok"));
                }
                var capLbl = CloudInspector.Find("CloudInspectCapacity")?.GetComponent<TextMeshProUGUI>();
                if (capLbl != null)
                {
                    capLbl.text = DatacenterPanel.CapacityText(sc, sc.InspectedFixture, item, live);
                }
            }
            var en = DisplayText.Locale == "en";
            if (day != StampedDay && CalendarStamp != null)
            {
                string[] dows = en
                    ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }
                    : new[] { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };
                var dow = dows[((day - 1) % 7 + 7) % 7];
                CalendarStamp.text = $"{dow}, {OfficeClock.DateText(day, en)}";
                StampedDay = day;
            }
            var lunch = t >= 720 && t < 780;
            var time = $"{t / 60:D2}:{t % 60:D2}";
            if (d.ContainsKey("night")) time += "   " + sc.Tx("Gece", "Night");
            else if (sc.Building || sc.Stage == "company" || d.GetInt("speed", 1) == 0) time += "  " + sc.Tx("Durdu", "Paused");
            else if (lunch) time += "  " + sc.Tx("Öğle", "Lunch");
            else if (t >= OfficeClock.CloseFor(sc.Sim.State)) time += "  " + sc.Tx("Paydos", "Closed");
            else if (t >= 1080) time += "  " + sc.Tx("Ek mesai", "Overtime");
            Watch.text = time;
            UpdateProgress(sc);
        }

        public string WorkerState(Menu080 sc, int index)
        {
            if (sc.Crew == null || index < 0 || index >= sc.Crew.Records.Count) return "vacant";
            var worker = sc.Crew.Records[index];
            var mode = worker.GetString("mode", "idle");
            if (mode == "work")
            {
                var scheduled = sc.Crew.ProjectedTask(sc.Sim, index);
                if (worker.GetString("goal", "") != "desk" || string.IsNullOrEmpty(scheduled)
                    || (sc.Sim.Phase == 8 && worker.GetString("work_task", "") != scheduled))
                    mode = "idle";
            }
            var minute = sc.Sim.Office.GetDouble("minute", 540.0);
            if (mode != "away" && mode != "walking" && minute >= 720.0 && minute < 780.0) return "lunch";
            if (mode == "walking")
            {
                var goal = worker.GetString("goal", "");
                if (goal == "entry") return "arriving";
                if (goal == "exit") return "leaving";
            }
            return mode;
        }

        public string StateLabel(Menu080 sc, string mode) => mode switch
        {
            "vacant" => sc.Tx("Açık pozisyon", "Vacant"),
            "away" => sc.Tx("Ofis dışında", "Away from office"),
            "arriving" => sc.Tx("Ofise geliyor", "Arriving"),
            "leaving" => sc.Tx("Ofisten çıkıyor", "Leaving"),
            "walking" => sc.Tx("Yürüyor", "Walking"),
            "work" => sc.Tx("Çalışıyor", "Working"),
            "break" => sc.Tx("Molada", "On break"),
            "lunch" => sc.Tx("Öğle arası", "Lunch"),
            _ => sc.Tx("Bekliyor", "Idle"),
        };

        private bool WorkingOnProject(Menu080 sc, int i)
        {
            return WorkerState(sc, i) == "work" && sc.Crew.ProjectedTask(sc.Sim, i) == "project";
        }

        private static string CalendarText(int day, int minute, bool en)
        {
            return $"{OfficeClock.DateText(day, en)}  {minute / 60:D2}:{minute % 60:D2}";
        }

        public string TermsLabel(Menu080 sc, string job, int selected = -1)
        {
            var terms = OfficeClock.Terms(sc.Sim.State, job, selected);
            return sc.Tx("Teslim: ", "Due: ")
                + CalendarText(terms.GetInt("day", 1), terms.GetInt("minute", 1080), DisplayText.Locale == "en")
                + "   ·   "
                + string.Format(sc.Tx("Gecikme: −{0} güven", "Late: −{0} trust"), terms.GetInt("trust_cost", 5));
        }

        private static double FounderWorkRate(Menu080 sc, bool includeStation = true)
        {
            var rate = 1.0;
            var s = sc.Sim;
            if (s.Founder.Count > 0)
            {
                var job = s.Office.GetString("job", "");
                switch (s.Founder.GetInt("skill", -1))
                {
                    case 0:
                        if (job == "client" || job == "custom") rate = 1.15;
                        break;
                    case 1:
                        if (job == "product" || job == "feature") rate = 1.25;
                        break;
                    case 2:
                        if (job == "support") rate = 1.35;
                        break;
                }
            }
            if (includeStation && !string.IsNullOrEmpty(sc.WorkingDesk) && sc.Data().GetDict("items").ContainsKey(sc.WorkingDesk))
                rate *= WorkstationConditions.Measure(s.State, sc.WorkingDesk).GetDouble("net_speed", 1.0) * OfficeClock.FounderFocus(s.State);
            return rate;
        }

        private string JobShortTitle(Menu080 sc)
        {
            var s = sc.Sim;
            var job = s.Office.GetString("job", "");
            if (job == "contract")
            {
                var offer = ContractBoard.Active(s.State);
                return sc.Tx(offer.GetString("title_tr", "Danışmanlık"), offer.GetString("title_en", "Consulting"));
            }
            return job switch
            {
                "client" => s.Selected == 0 ? sc.Tx("Mahalle sitesi", "Local website") : sc.Tx("Klinik randevu uygulaması", "Clinic booking app"),
                "custom" => sc.Tx("Özel randevu işi", "Custom booking app"),
                "product" => sc.Own(sc.Tx("Randevu ürünü", "Booking product")),
                "support" => sc.Tx("Müşteri desteği", "Customer support"),
                "feature" => sc.Tx("Yeni özellik", "New feature"),
                _ => "",
            };
        }

        private string JobFullTitle(Menu080 sc)
        {
            var s = sc.Sim;
            var lbl = JobShortTitle(sc);
            var job = s.Office.GetString("job", "");
            if (job == "contract") lbl += $"  ·  +${ContractBoard.Active(s.State).GetInt("fee", 0)}";
            else if (job == "client" && s.Selected >= 0 && s.Selected < Shift.Offers.Count) lbl += $"  ·  +${Shift.Offers[s.Selected].GetInt("fee", 480)}";
            else if (job == "product") lbl += "  ·  −$180";
            else if (job == "custom") lbl += "  ·  +$340";
            return lbl;
        }

        public void UpdateProgress(Menu080 sc)
        {
            var d = sc.Sim.Office;
            var job = d.GetString("job", "");
            if (string.IsNullOrEmpty(job)) return;
            var p = Mathf.Clamp01((float)OfficeClock.Progress(sc.Sim.State));
            var pctText = $"{Mathf.FloorToInt(100f * p)}%";
            var minute = d.GetDouble("minute", 540.0);
            var lunch = minute >= 720.0 && minute < 780.0;
            var isProjectJob = job == "client" || job == "custom" || job == "product" || job == "contract";
            var teamActive = false;
            if (sc.Crew != null && isProjectJob)
            {
                for (var i = 0; i < sc.Crew.Records.Count && i < sc.Crew.Members.Count; i++)
                {
                    if (sc.Crew.Members[i].Count > 0 && WorkingOnProject(sc, i)) { teamActive = true; break; }
                }
            }
            var activeWork = sc.Working || teamActive;

            if (PillBar != null) PillBar.sizeDelta = new Vector2(84f * p, 6f);
            if (PillRatio != null) PillRatio.text = pctText;
            if (PillDot != null)
            {
                PillDot.color = (activeWork && !lunch && d.GetInt("speed", 1) > 0 && sc.Stage != "company")
                    ? MenuStyle071.Hex("#227A46")
                    : ((d.GetInt("speed", 1) == 0 || lunch || minute >= OfficeClock.CloseFor(sc.Sim.State)) ? MenuStyle071.Hex("#B47A16") : Fill);
            }
            if (Bar == null) return;
            Bar.sizeDelta = new Vector2(352f * p, 8f);
            if (Ratio != null) Ratio.text = pctText;
            var left = Mathf.CeilToInt((float)OfficeClock.Left(sc.Sim.State));
            var state = sc.Tx("Masaya dön", "Return to desk");
            if (sc.Working)
                state = OfficeClock.FounderFocus(sc.Sim.State) < 1.0 ? sc.Tx("Mola gerek (-%8)", "Break due (-8%)") : sc.Tx("Çalışıyor", "Working");
            else if (teamActive) state = sc.Tx("Ekip çalışıyor", "Team at work");
            else if (sc.CoffeeTime > 0f) state = sc.Tx("Kahve molası", "Coffee break");
            else if (sc.Crew != null && sc.Crew.CoffeeUser == -2) state = sc.Tx("Kahveye gidiyor", "Going for coffee");
            else if (sc.SceneWork || sc.Arrival != null) state = sc.Tx("Masaya gidiyor", "Going to desk");
            if (lunch) state = sc.Tx("Öğle arası", "Lunch break");
            if (minute >= OfficeClock.CloseFor(sc.Sim.State)) state = sc.Tx("Paydos", "Closed");
            if (d.GetInt("speed", 1) == 0 || sc.Stage == "company") state = sc.Tx("Duraklatıldı", "Paused");

            if (Estimate != null) Estimate.text = "";
            if (Deadline != null) Deadline.text = "";
            if (isProjectJob)
            {
                var en = DisplayText.Locale == "en";
                state = $"{OfficeClock.StageName(sc.Sim.State, en)}  ·  {state}";

                var team = new List<Dictionary<string, object>>();
                int assigned = 0;
                int ended = 0;
                if (sc.Crew != null)
                {
                    int n = Mathf.Min(sc.Crew.Members.Count, sc.Crew.Records.Count);
                    for (var i = 0; i < n; i++)
                    {
                        var member = sc.Crew.Members[i];
                        if (member == null || member.Count == 0 || member.GetString("role", "") == "sales") continue;
                        if (i >= sc.Crew.Seats.Count || !float.IsFinite(sc.Crew.Seats[i].x) || !float.IsFinite(sc.Crew.Seats[i].z)) continue;
                        var duty = sc.Crew.DutyFor(i);
                        if (duty == "support" || duty == "off") continue;
                        assigned++;
                        var worker = sc.Crew.Records[i];
                        if (worker.GetString("goal", "") == "exit") ended++;
                        else if (WorkingOnProject(sc, i))
                        {
                            team.Add(new Dictionary<string, object>
                            {
                                ["role"] = member.GetString("role", ""),
                                ["trait"] = member.GetString("trait", ""),
                                ["rate"] = sc.Crew.StationRate(sc.Sim, i),
                            });
                        }
                    }
                }
                var closeMin = OfficeClock.CloseFor(sc.Sim.State);
                var withOwner = OfficeClock.OwnerMinutes(sc.Sim.State) > 0.0 && sc.Working && minute < closeMin;
                if (Estimate != null)
                {
                    if (!withOwner && team.Count == 0)
                    {
                        var nextShift = minute >= closeMin || (assigned > 0 && ended == assigned);
                        Estimate.text = nextShift
                            ? sc.Tx("Çalışma tahmini: sonraki vardiya bekleniyor", "Work ETA: waiting for next shift")
                            : sc.Tx("Çalışma tahmini: aktif çalışma yok", "Work ETA: no active work");
                    }
                    else
                    {
                        var end = OfficeClock.EstimatedFinish(sc.Sim.State, FounderWorkRate(sc), team, withOwner);
                        Estimate.text = sc.Tx("Çalışma tahmini: ", "Work ETA: ") + CalendarText(d.GetInt("day", 1) + end.X, end.Y, en);
                    }
                }

                var terms = d.GetDict("deadline");
                if (Deadline != null)
                {
                    if (terms.Count == 0) Deadline.text = sc.Tx("Bağlayıcı teslim: yok (eski kayıt)", "Contractual deadline: none (legacy save)");
                    else
                    {
                        var curDay = d.GetInt("day", 1);
                        var late = curDay > terms.GetInt("day", 1) || (curDay == terms.GetInt("day", 1) && minute > terms.GetDouble("minute", 1080.0));
                        Deadline.text = (late ? sc.Tx("Gecikti · Güven kesintisi işlendi: ", "Overdue · Trust penalty applied: ") : sc.Tx("Bağlayıcı teslim: ", "Contractual deadline: "))
                            + CalendarText(terms.GetInt("day", 1), terms.GetInt("minute", 1080), en);
                    }
                }
            }
            if (Detail != null) Detail.text = $"{state}  ·  {sc.Tx("Kalan", "Left")} {left / 60:D2}:{left % 60:D2}";
        }

        public void ProgressPanel(Menu080 sc, RectTransform panel)
        {
            var header = GlassPanel(panel, 0, 0, panel.sizeDelta.x, 34, Head, HeadLip, "JobPopupHeader");
            var title = sc.Put(JobFullTitle(sc), 12, 7, (int)(panel.sizeDelta.x - 118), 20, 13, OnPrimary, header);
            title.name = "ProjectTitle";
            title.overflowMode = TextOverflowModes.Ellipsis;

            var pinBtn = sc.Btn("PinJobPopup", JobPopupPinned ? sc.Tx("Bırak", "Unpin") : sc.Tx("Sabitle", "Pin"), () => ToggleJobPin(sc), (int)(panel.sizeDelta.x - 100), 5, 62, 24, JobPopupPinned, header);
            MenuStyle071.ApplyButtonColors(
                pinBtn,
                JobPopupPinned ? MenuStyle071.Hex("#4E6F9E") : MenuStyle071.Hex("#2A5FB5"),
                MenuStyle071.Hex("#5476A8"),
                JobPopupPinned ? MenuStyle071.Hex("#4E6F9E") : MenuStyle071.Hex("#2A5FB5"),
                MenuStyle071.Hex("#2A5FB5"),
                JobPopupPinned ? MenuStyle071.Hex("#688AB8") : MenuStyle071.Hex("#1D2F4A"),
                OnPrimary,
                OnPrimary,
                11,
                true);

            var closeBtn = sc.Btn("CloseJobPopup", "×", () => CloseJobPopup(sc), (int)(panel.sizeDelta.x - 32), 5, 24, 24, false, header);
            MenuStyle071.ApplyButtonColors(
                closeBtn,
                MenuStyle071.Hex("#2A5FB5"),
                Danger,
                MenuStyle071.Hex("#2A5FB5"),
                MenuStyle071.Hex("#2A5FB5"),
                MenuStyle071.Hex("#1D2F4A"),
                OnPrimary,
                OnPrimary,
                12,
                true);

            var track = UiHelpers.CreatePanel("Track", panel, Track);
            track.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(track, 12, 44, 352, 8);
            Bar = UiHelpers.CreatePanel("Bar", track, Fill);
            Bar.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(Bar, 0, 0, 0, 8);
            Ratio = sc.Put("0%", 368, 39, 34, 18, 12, Head, panel);
            Ratio.alignment = TextAlignmentOptions.Right;
            Detail = sc.Put("", 12, 58, (int)(panel.sizeDelta.x - 24), 18, 12, TextPri, panel);
            Detail.name = "ProjectStageAndWorkLeft";
            Detail.overflowMode = TextOverflowModes.Ellipsis;
            Estimate = sc.Put("", 12, 78, (int)(panel.sizeDelta.x - 24), 18, 12, TextSec, panel);
            Estimate.name = "ProjectFinishEstimate";
            Estimate.overflowMode = TextOverflowModes.Ellipsis;
            Deadline = sc.Put("", 12, 98, (int)(panel.sizeDelta.x - 24), 18, 12, Amber, panel);
            Deadline.name = "ProjectDeadline";
            Deadline.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static void StylePopupActionButton(Button b, bool isPrimary, bool isCancel)
        {
            if (b == null) return;
            if (isCancel)
            {
                MenuStyle071.ApplyButtonColors(
                    b,
                    ErrBg,
                    MenuStyle071.Hex("#F3DFDF"),
                    ErrBg,
                    MenuStyle071.Hex("#E1E5EC99"),
                    ErrEdge,
                    ErrInk,
                    TextSec,
                    12,
                    true);
            }
            else if (isPrimary && b.interactable)
            {
                MenuStyle071.ApplyButtonColors(
                    b,
                    Head,
                    MenuStyle071.Hex("#3D7FE0"),
                    Head,
                    MenuStyle071.Hex("#E1E5EC99"),
                    HeadLip,
                    OnPrimary,
                    TextSec,
                    12,
                    true);
            }
            else
            {
                MenuStyle071.ApplyButtonColors(
                    b,
                    GlassSoft,
                    MenuStyle071.Hex("#E8ECF3"),
                    GlassSoft,
                    MenuStyle071.Hex("#E1E5EC99"),
                    Border,
                    TextPri,
                    TextSec,
                    12,
                    true);
            }
        }

        /// <summary>The running job inside the info strip; clicking it opens the details.</summary>
        private void DrawActiveJobPill(Menu080 sc, RectTransform strip)
        {
            const int x = 470, w = 320, h = 30;
            if (string.IsNullOrEmpty(sc.Sim.Office.GetString("job", "")))
            {
                JobPopupOpen = false;
                JobPopupPinned = false;
                var idle = sc.Put(sc.Tx("Şu an aktif iş yok", "No active job"), x + 12, 5, w - 24, 28, 14, TextSec, strip);
                idle.name = "NoActiveJob";
                idle.alignment = TextAlignmentOptions.Center;
                return;
            }
            var hit = sc.Btn("ActiveJobPillBtn", "", () => ToggleJobPopup(sc), x, 4, w, h, false, strip);
            MenuStyle071.ApplyButtonColors(hit, Color.clear, MenuStyle071.Hex("#1F243010"), MenuStyle071.Hex("#1F24301C"), Color.clear, Color.clear, TextPri, TextSec, 14, false);
            var pill = hit.transform;

            var dotRt = UiHelpers.CreatePanel("ActiveJobDot", pill, Fill);
            dotRt.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(dotRt, 8, 11, 8, 8);
            PillDot = dotRt.GetComponent<Image>();

            var nameLbl = sc.ManagementMenu.BoardLine(sc, pill, "ActiveJobPillName", JobShortTitle(sc), 24, 2, 156, 26, 14, TextPri);
            nameLbl.alignment = TextAlignmentOptions.MidlineLeft;
            nameLbl.raycastTarget = false;

            var track = UiHelpers.CreatePanel("PillTrack", pill, Track);
            track.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(track, 184, 12, 84, 6);
            PillBar = UiHelpers.CreatePanel("PillBar", track, Fill);
            PillBar.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(PillBar, 0, 0, 0, 6);

            PillRatio = sc.Put("0%", 272, 2, 42, 26, 14, TextPri, pill);
            PillRatio.name = "ActiveJobPillPct";
            PillRatio.raycastTarget = false;
            PillRatio.alignment = TextAlignmentOptions.MidlineRight;
        }

        private void DrawJobPopup(Menu080 sc)
        {
            if (!(JobPopupOpen || JobPopupPinned)) return;

            var popY = sc.Paper.Find("EmergencyStrip") != null ? 102 : 64;
            var (_, _, actions) = Decisions(sc);
            var popH = actions.Count > 0 ? 166 : 128;
            var popup = GlassPanel(sc.Paper, 434, popY, 412, popH, GlassSheet, Hairline, "ActiveJobPopup");
            ProgressPanel(sc, popup);
            if (JobPopupFocusPending)
            {
                JobPopupFocusPending = false;
                var target = popup.Find("JobPopupHeader")?.Find("CloseJobPopup")?.GetComponent<Button>()
                    ?? popup.Find("JobPopupHeader")?.Find("PinJobPopup")?.GetComponent<Button>();
                if (target != null) target.Select();
            }
            if (actions.Count == 0) return;
            var gap = 8;
            var btnW = Mathf.FloorToInt((388f - gap * (actions.Count - 1)) / Mathf.Max(1, actions.Count));
            for (var i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                var isCancel = a.Id == "CancelJob";
                var isPri = i == 0 && !isCancel;
                var b = sc.Btn(a.Id, a.Label, a.Callback, 12 + i * (btnW + gap), 124, btnW, 30, isPri, popup);
                b.interactable = !a.Disabled;
                StylePopupActionButton(b, isPri, isCancel);
            }
        }

        public (string Title, string Subtitle, List<(string Id, string Label, Action Callback, bool Disabled)> Actions) Decisions(Menu080 sc)
        {
            var s = sc.Sim;
            var d = s.Office;
            var actions = new List<(string Id, string Label, Action Callback, bool Disabled)>();
            var title = "";
            var subtitle = sc.Tx("Mesai 09.00–18.00   ·   Öğle arası 12.00–13.00", "Work 09:00–18:00   ·   Lunch 12:00–13:00");
            var minute = d.GetDouble("minute", 540.0);
            var job = d.GetString("job", "");

            if (minute >= OfficeClock.CloseFor(s.State) && (s.Phase == 0 || s.Phase == 1 || s.Phase == 2 || s.Phase == 8 || (s.Phase == 3 && !s.Product)))
            {
                title = sc.Tx("Mesai sona erdi", "Shift ended");
                subtitle = sc.Tx("Yarım kalan işini yarın sürdürebilirsin.", "You can resume unfinished work tomorrow.");
                actions.Add(("NextDay", sc.Tx("Günü kapat", "Close day"), () => sc.OfficeAction("next"), false));
            }
            else if (!string.IsNullOrEmpty(job))
            {
                if (sc.SceneWork || sc.Arrival != null || sc.CoffeeTime > 0f)
                    actions.Add(("StopJob", sc.Tx("Ara ver", "Step away"), sc.PauseOrder, false));
                else
                    actions.Add(("DeskJob", sc.Tx("Masaya dön", "Resume at desk"), () => sc.StartSceneWork(sc.WorkingDesk), false));
            }
            else
            {
                switch (s.Phase)
                {
                    case 2:
                        title = s.BoardLog.Count > 0
                            ? sc.Tx("Danışmanlık tahsilatı   ·   $", "Consulting receipts   ·   $") + d.GetDict("history").GetInt("revenue", 0)
                            : sc.Tx("Teslim edildi   ·   +$", "Delivered   ·   +$") + s.Invoice;
                        subtitle = sc.Tx("Özel iş 3 sa · İptal %20 ($68) · Nakit yetmezse −5 güven", "Custom job 3 h · Cancel 20% ($68) · Shortfall costs 5 trust");
                        actions.Add(("CustomJob", sc.Tx("Özel iş   +$340", "Custom job   +$340"), () => sc.Order("custom"), false));
                        actions.Add(("ProductJob", sc.Tx("Kendi ürününü kur   −$180", "Build your own product   −$180"), () => sc.ProductSetup.Open(sc), s.Cash < 180));
                        break;
                    case 5:
                        title = string.Format(sc.Tx("{0} yayına hazır", "{0} is ready to launch"), ProductPortfolioPanel.NameOf(sc, "booking"));
                        subtitle = sc.Tx("Kurulum ödendi. İlk müşteri bekliyor.", "Setup paid. Your first customer is waiting.");
                        actions.Add(("Activate", sc.Tx("Lansmana geç   +$250", "Go to launch   +$250"), () => sc.Garage.Open(sc), false));
                        break;
                    case 6:
                        title = sc.Tx("Sunucu dolu   ·   1/1", "Server full   ·   1/1");
                        subtitle = sc.Tx("İkinci müşteri için ek kapasite gerekiyor.", "Your second customer needs extra capacity.");
                        actions.Add(("WaitClient", sc.Tx("Sıraya al", "Waitlist"), () => sc.OfficeAction("wait"), false));
                        actions.Add(("Rent", sc.Tx("Kirala   −$120 / +$160", "Rent   −$120 / +$160"), () => sc.OfficeAction("rent"), s.Cash < 120));
                        break;
                    case 3:
                        if (!s.Product)
                        {
                            title = sc.Tx("Özel iş teslim edildi   ·   +$340", "Custom job delivered   ·   +$340");
                            subtitle = sc.Tx("Toplam danışmanlık geliri", "Total consulting revenue") + $"   ${d.GetDict("history").GetInt("revenue", 0)}";
                            actions.Add(("NextDay", sc.Tx("Yeni iş gününe geç", "Next workday"), () => sc.OfficeAction("next"), false));
                        }
                        else if (sc.Evening)
                        {
                            title = sc.Tx("Gece nöbeti", "Night duty");
                            var start = minute < OfficeClock.Close
                                ? sc.Tx("Seçim günü 18:00’de kapatır.", "Choosing cover closes the day at 18:00.")
                                : sc.Tx("Seçim geceyi başlatır.", "Choosing cover starts the night.");
                            subtitle = start + " " + sc.Tx("Kurucu çağrılırsa yarın 2 saat kaybeder.", "If called, the founder loses 2 hours tomorrow.");
                            actions.Add(("BackDay", sc.Tx("Geri", "Back"), () => sc.OfficeAction("evening"), false));
                            actions.Add(("Off", sc.Tx("Nöbetsiz", "None"), () => sc.OfficeAction("off"), false));
                            actions.Add(("OnCall", sc.Tx("Kurucu", "Founder"), () => sc.OfficeAction("founder"), false));
                            actions.Add(("TechCall", sc.Tx("Uzman $90", "Expert $90"), () => sc.OfficeAction("tech"), !s.HasOnCallSpecialist() || s.Cash < 90));
                        }
                        else
                        {
                            title = $"{sc.Tx("Hizmet açık", "Service live")}   ·   {s.Load}/{s.Capacity}";
                            subtitle = minute < OfficeClock.Close
                                ? sc.Tx("Günü şimdi kapatırsan saat 18:00’e geçer. Nöbet isteğe bağlıdır.", "Closing now advances to 18:00. Night cover is optional.")
                                : sc.Tx("Geceyi nöbetsiz başlat veya nöbet politikasını seç.", "Start the night without cover, or choose a duty policy.");
                            actions.Add(("TeamDay", sc.Tx("Nöbetsiz kapat", "Close without cover"), () => sc.OfficeAction("team"), false));
                            actions.Add(("Evening", sc.Tx("Nöbet", "On call"), () => sc.OfficeAction("evening"), false));
                            if (s.Backup < 2)
                                actions.Add(("Backup", s.Backup == 0 ? sc.Tx("Yedek $80", "Backup $80") : sc.Tx("Prova $65", "Drill $65"), () => sc.OfficeAction(s.Backup == 0 ? "backup" : "restore"), s.Cash < (s.Backup == 0 ? 80 : 65)));
                        }
                        break;
                    case 7:
                        var report = OfficeClock.NightInfo(s.State);
                        title = sc.Tx("Gece vardiyası", "Overnight coverage");
                        if (report.GetBool("waiting", false))
                        {
                            title = sc.Tx("02:00 · Sunucu arızası", "02:00 · Server incident");
                            subtitle = NightMetrics(sc, report);
                            actions.Add(("Morning", sc.Tx("Onayla ve sürdür", "Acknowledge & resume"), () => sc.OfficeAction("morning"), false));
                        }
                        else
                        {
                            subtitle = sc.Tx("Saat ilerliyor. Sabah raporu 09:00’da açılır.", "The clock is running. The morning report opens at 09:00.");
                        }
                        break;
                    case 4:
                        title = sc.Tx("Sabah raporu", "Morning report");
                        var mRep = OfficeClock.NightInfo(s.State);
                        subtitle = mRep.Count > 0
                            ? NightMetrics(sc, mRep)
                            : string.Format(sc.Tx("Destek {0}   ·   Veri kaybı {1}   ·   Güven {2}%", "Tickets {0}   ·   Lost records {1}   ·   Trust {2}%"), s.Queue, s.Lost, s.Trust);
                        actions.Add(("TeamDay", sc.Tx("Ekibe dön", "Start team shift"), () => sc.OfficeAction("team"), false));
                        break;
                    case 8:
                        title = sc.Tx("Kurucu   ·   Görev seç", "Founder   ·   Select a task");
                        subtitle = string.Format(sc.Tx("Destek kuyruğu {0}   ·   Kalan kurucu saati {1}", "Open tickets {0}   ·   Founder hours left {1}"), s.Queue, s.Time);
                        var supClear = Mathf.Min(s.Queue, s.Time);
                        var devHours = Mathf.Max(0, 6 - s.FeaturePoints());
                        var supTxt = supClear > 0 ? string.Format(sc.Tx("Destek · Kuyruk -{0}", "Support · Queue -{0}"), supClear) : sc.Tx("Destek", "Support");
                        var devTxt = devHours > 0 ? string.Format(sc.Tx("Geliştir · ~{0} saat", "Develop · ~{0} h"), devHours) : sc.Tx("Geliştir", "Develop");
                        actions.Add(("Support", supTxt, () => sc.Order("support"), s.Queue == 0 || s.Time == 0));
                        actions.Add(("Feature", devTxt, () => sc.Order("feature"), s.FeaturePoints() >= 6 || s.Time == 0));
                        if (s.SelectedProduct() != "booking")
                            subtitle += $"   ·   {ProductPortfolioPanel.NameOf(sc, s.SelectedProduct())} {s.FeaturePoints()}/6";
                        actions.Add(("NextDay", sc.Tx("Günü kapat", "Close day"), () => sc.OfficeAction("next"), false));
                        break;
                }
                if (sc.GettingUp) actions.Clear();
            }

            if (s.Phase == 8 && d.ContainsKey("night"))
            {
                var report = OfficeClock.NightInfo(s.State);
                title = sc.Tx("Gece vardiyası", "Overnight coverage");
                subtitle = NightMetrics(sc, report);
                actions.Clear();
                if (report.GetBool("waiting", false))
                    actions.Add(("Morning", sc.Tx("Onayla ve sürdür", "Acknowledge & resume"), () => sc.OfficeAction("morning"), false));
            }
            else if (s.Phase == 8 && s.Day >= 4 && sc.Evening)
            {
                title = sc.Tx("Gece nöbeti", "Night coverage");
                actions.Clear();
                actions.Add(("BackDay", sc.Tx("Geri", "Back"), () => sc.OfficeAction("saas_continue"), false));
                actions.Add(("Off", sc.Tx("Nöbetsiz", "No cover"), () => sc.OfficeAction("saas_none"), false));
                actions.Add(("OnCall", sc.Tx("Kurucu", "Founder"), () => sc.OfficeAction("saas_founder"), false));
                actions.Add(("TechCall", sc.Tx("Uzman $90", "Expert $90"), () => sc.OfficeAction("saas_expert"), !s.HasOnCallSpecialist() || s.Cash < 90));
            }
            else if (s.Phase == 8 && s.Day >= 4 && !sc.GettingUp)
            {
                for (var i = 0; i < actions.Count; i++)
                {
                    if (actions[i].Id == "NextDay")
                    {
                        actions[i] = ("ContinueLiveSaaS", sc.Tx("Yeni SaaS günü sürdür", "Continue SaaS day"), () => sc.OfficeAction("saas_continue"), false);
                        var hold = s.ManagedHandoffBlock();
                        actions.Add(("EnterHosting", sc.Tx("Altyapıya geç", "Go to hosting"), () => sc.OfficeAction("saas_host"), !string.IsNullOrEmpty(hold)));
                        if (hold == "first_day")
                            subtitle = sc.Tx("Yeni DB müşterisine önce bir gün hizmet ver.", "Serve the new DB customer for one day before moving on.");
                        else if (hold == "plant_due")
                            subtitle = sc.Tx("Önce sistem odasının birikmiş güç giderini karşıla.", "Settle the server room power balance before moving on.");
                        else if (hold == "credit")
                            subtitle = sc.Tx("Önce bekleyen SLA telafisini karşıla.", "Settle the outstanding SLA credit before moving on.");
                        else if (s.Subscribers.GetDict("managed").GetList("customers").Count > 0 || s.Subscribers.GetDict("managed").GetDict("sla").Count > 0)
                            subtitle = sc.Tx("Altyapıya geçiş SaaS tahsilatını bitirir; kayıtlar korunur.", "Hosting ends daily SaaS billing; account history is kept.");
                        break;
                    }
                }
            }

            if (OfficeClock.Penalty(s.State) > 0)
                actions.Add(("CancelJob", $"{sc.Tx("İşi iptal et", "Cancel job")}  −${OfficeClock.Penalty(s.State)}", sc.RequestCancel, false));
            return (title, subtitle, actions);
        }

        public string NightPolicy(Menu080 sc, Dictionary<string, object> r)
        {
            var idx = Mathf.Clamp(r.GetInt("policy", 0), 0, 2);
            return idx switch
            {
                1 => sc.Tx("Kurucu icapta", "Founder on call"),
                2 => sc.Tx("Uzman icapta", "Expert on call"),
                _ => sc.Tx("İcap yok", "No cover"),
            };
        }

        public string NightMetrics(Menu080 sc, Dictionary<string, object> r)
        {
            if (!r.GetBool("fault", false))
                return string.Format(sc.Tx("Olaysız gece · Çağrı yok · Sabit nöbet bedeli ${0}", "Quiet night · No call-out · Fixed cover ${0}"), r.GetInt("fee", 0));
            return string.Format(sc.Tx("Müdahale {0} sa · Çözüm {1} sa · Bekleyen talep {2} · Kayıp kayıt {3} · Nöbet ${4}", "Response {0} h · Restored {1} h · Tickets {2} · Records lost {3} · Cover ${4}"),
                r.GetInt("response", 0), r.GetInt("recovery", 0), r.GetInt("queue", 0), r.GetInt("lost", 0), r.GetInt("fee", 0));
        }

        public void NightPanel(Menu080 sc, Transform p, int x, int y, int width)
        {
            var r = OfficeClock.NightInfo(sc.Sim.State);
            var liveMorning = sc.Sim.Phase == 8 && !sc.Sim.Office.ContainsKey("night") && sc.Sim.Office.ContainsKey("night_report");
            var morning = sc.Sim.Phase == 4 || liveMorning;
            var legacy = morning && r.Count == 0;
            if (legacy)
            {
                r = new Dictionary<string, object>
                {
                    ["fault"] = sc.Sim.Response > 0,
                    ["response"] = sc.Sim.Response,
                    ["recovery"] = sc.Sim.Recovery,
                    ["queue"] = sc.Sim.Queue,
                    ["lost"] = sc.Sim.Lost,
                };
            }
            var waiting = r.GetBool("waiting", false) && !morning;
            var known = morning || waiting || r.GetBool("acknowledged", false);
            var card = GlassPanel(p, x, y, width, known ? 152 : 99, GlassSheet, Hairline, "NightOperations");
            var accent = waiting ? Amber : Ice;
            var title = sc.Tx("Gece vardiyası", "Night shift");
            if (morning) title = legacy ? sc.Tx("Sabah raporu", "Morning report") : sc.Tx("09:00  /  Sabah raporu", "09:00  /  Morning report");
            else if (waiting) title = sc.Tx("02:00  /  Sunucu arızası · Saat durdu", "02:00  /  Server incident · Clock paused");
            else if (known) title = sc.Tx("Müdahale onaylandı", "Response acknowledged");
            var heading = sc.Put(title, 20, 9, width - 272, 35, 22, accent, card);
            heading.name = "NightHeading";
            var policyLine = legacy
                ? sc.Tx("Eski kayıt · Nöbet politikası ve bedeli kaydedilmemiş.", "Legacy save · Cover policy and fee were not recorded.")
                : $"{NightPolicy(sc, r)}{string.Format(sc.Tx("   ·   Sabit nöbet bedeli ${0}", "   ·   Fixed cover ${0}"), r.GetInt("fee", 0))}";
            var info = sc.Put(policyLine, 20, 46, width - 280, 30, 16, TextPri, card);
            info.name = "NightPolicy";
            if (known)
            {
                if (r.GetBool("fault", false))
                {
                    (string label, string val)[] values =
                    {
                        (sc.Tx("Müdahale", "Response"), $"{r.GetInt("response", 0)} h"),
                        (sc.Tx("Hizmete dönüş", "Service restored"), $"{r.GetInt("recovery", 0)} h"),
                        (sc.Tx("Bekleyen talep", "Pending tickets"), r.GetInt("queue", 0).ToString()),
                        (sc.Tx("Kayıp kayıt", "Lost records"), r.GetInt("lost", 0).ToString()),
                    };
                    var cell = (width - 40f) / 4f;
                    for (var i = 0; i < values.Length; i++)
                    {
                        var px = 20 + Mathf.RoundToInt(i * cell);
                        sc.Put(values[i].label, px, 85, Mathf.FloorToInt(cell) - 7, 21, 13, TextSec, card);
                        var numText = DisplayText.Locale != "en" ? values[i].val.Replace(" h", " sa") : values[i].val;
                        var num = sc.Put(numText, px, 107, Mathf.FloorToInt(cell) - 7, 29, 19, i == 0 ? accent : TextPri, card);
                        num.name = $"NightMetric{i}";
                    }
                }
                else
                {
                    sc.Put(sc.Tx("Kesinti veya çağrı olmadı. Ek çağrı ücreti $0.", "No outage or call-out. Additional call-out pay $0."), 20, 91, width - 40, 36, 16, Emerald, card);
                }
            }
            if (waiting || morning)
            {
                var action = waiting ? "morning" : (liveMorning ? "saas_morning" : "team");
                var label = waiting ? sc.Tx("Onayla ve sürdür", "Acknowledge & resume") : sc.Tx("Ekibe dön", "Start team shift");
                var btn = sc.Btn(waiting ? "Morning" : "TeamDay", label, () => sc.OfficeAction(action), width - 251, 17, 231, 42, true, card);
                MenuStyle071.ApplyButtonColors(btn, Head, MenuStyle071.Hex("#3D7FE0"), Head, Head, HeadLip, OnPrimary, OnPrimary, 13, true);
            }
            else
            {
                var msg = sc.Put(sc.Tx("Sabah raporu 09:00", "Morning report 09:00"), width - 248, 24, 225, 27, 15, TextSec, card);
                msg.alignment = TextAlignmentOptions.Right;
            }
        }

        public string OvertimeText(Menu080 sc, Dictionary<string, object> q)
        {
            return string.Format(sc.Tx("Prim ${0}  ·  Kişi başı: enerji −{1} / stres +{2}", "Premium ${0}  ·  Per worker: energy −{1} / stress +{2}"),
                q.GetInt("premium", 0), Mathf.Abs(q.GetInt("energy", 0)), Mathf.Abs(q.GetInt("stress", 0)));
        }

        public void GuidePreference(Menu080 sc, string value)
        {
            FounderGuide.SetMode(sc.Sim.State, value);
            sc.Refresh();
        }

        public void GuideAction(Menu080 sc, string route)
        {
            switch (route)
            {
                case "shop":
                    if (!sc.Building) sc.ToggleBuild();
                    sc.BuildCategory = 0;
                    sc.Station.Choose(sc, 0);
                    sc.ChooseTool("station");
                    break;
                case "team":
                    sc.ManagementMenu.Category = 0;
                    sc.Section(3);
                    break;
                case "assign":
                    foreach (var person in sc.Sim.Employees())
                    {
                        if (person != null && person.Count > 0)
                        {
                            sc.ManagementMenu.OpenHybrid(sc, "", person.GetString("id", ""));
                            return;
                        }
                    }
                    sc.ManagementMenu.Category = 0;
                    sc.Section(3);
                    break;
                default:
                    sc.Section(0);
                    break;
            }
        }

        public string[] GuideCopy(Menu080 sc, Dictionary<string, object> g)
        {
            int step = g.GetInt("step", 1);
            string id = g.GetString("id", "");
            string route = g.GetString("route", "jobs");
            bool hired = g.GetBool("hired", false);

            if ((step == 2 || step == 3 || step == 4) && sc.Sim.Office.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(sc.Sim.State))
            {
                g["route"] = "jobs";
                return new[]
                {
                    sc.Tx("Mesai sona erdi", "Shift ended"),
                    sc.Tx("Günü kapat. Yarım kalan işine yarın devam edebilirsin.", "Close the day to resume unfinished work tomorrow."),
                    sc.Tx("İşleri aç", "Open jobs"),
                };
            }
            if (route == "shop" && step > 1)
            {
                if (id == "staff" && hired && g.GetInt("reachable_desks", 0) == 0)
                {
                    return new[]
                    {
                        sc.Tx("İstasyon gerekiyor", "Workstation needed"),
                        sc.Tx("İnşa [B] ile Starter istasyon kur; sonra çalışanına masa ata.", "Build a Starter station with [B], then assign your hire."),
                        sc.Tx("İnşa modunu aç [B]", "Open build mode [B]"),
                    };
                }
                return new[]
                {
                    sc.Tx("İşe devam et", "Resume work"),
                    sc.Tx("İnşa [B] ile erişilebilir bir Starter istasyon kur.", "Set up a reachable Starter station in Build [B] mode."),
                    sc.Tx("İnşa modunu aç [B]", "Open build mode [B]"),
                };
            }
            switch (id)
            {
                case "station":
                    return new[]
                    {
                        sc.Tx("İlk istasyonunu kur", "Set up your first desk"),
                        sc.Tx("İnşa [B] modunda Starter istasyonunu ofise yerleştir.", "Place the Starter station in the office using Build [B] mode."),
                        sc.Tx("İnşa modunu aç [B]", "Open build mode [B]"),
                    };
                case "client":
                    return new[]
                    {
                        sc.Tx("İlk müşterini seç", "Choose your first client"),
                        sc.Tx("İki teklifi teslim tarihi ve ücretine göre karşılaştır.", "Compare the two offers by deadline and pay."),
                        sc.Tx("Teklifleri karşılaştır", "Compare offers"),
                    };
                case "delivery":
                    return new[]
                    {
                        sc.Tx("İlk faturanı tahsil et", "Collect your first payment"),
                        sc.Tx("İş, masada çalıştıkça ilerler. Ücret teslimatta kasaya girer.", "Work at the desk to progress. Your client pays on delivery."),
                        sc.Tx("İşin durumunu gör", "View job progress"),
                    };
                case "direction":
                    return new[]
                    {
                        sc.Tx("Büyüme yolunu seç", "Choose how to grow"),
                        sc.Tx("Kendi ürününü kur veya özel işlerle sermaye biriktir.", "Build your own product or take on more client work to grow your cash."),
                        sc.Tx("İki yolu da incele", "Explore both paths"),
                    };
                case "staff":
                    if (hired)
                    {
                        if (!g.GetBool("has_free_desk", false))
                        {
                            return new[]
                            {
                                sc.Tx("Çalışanına masa ata", "Assign a workstation"),
                                sc.Tx("Boş istasyon yok: Masa Planı'ndan paylaş veya İnşa [B] ile yeni istasyon kur.", "No free station: share a desk in Desk Planner or build a new one [B]."),
                                sc.Tx("Masa planını aç", "Open desk planner"),
                            };
                        }
                        return new[]
                        {
                            sc.Tx("Çalışanına masa ata", "Assign a workstation"),
                            sc.Tx("İlk çalışanına PC olan, ulaşılabilir bir çalışma yeri ayır.", "Give your first hire a reachable workstation with a PC."),
                            sc.Tx("Masa planını aç", "Open desk planner"),
                        };
                    }
                    return new[]
                    {
                        sc.Tx("İlk çalışanını işe al", "Hire your first employee"),
                        sc.Tx("Adayın ücretini ve becerisini incele. Sonra bir istasyon ata.", "Review pay and skills, then assign your new hire a workstation."),
                        sc.Tx("Adayları gör", "View candidates"),
                    };
                default:
                    return Array.Empty<string>();
            }
        }

        private static Button CompactToggle(Menu080 sc, Transform p, string id, string caption, Action cb, int x, int y)
        {
            var b = sc.Btn(id, caption, cb, x, y, 28, 26, false, p);
            MenuStyle071.ApplyButtonColors(
                b,
                GlassSoft,
                MenuStyle071.Hex("#E8ECF3"),
                MenuStyle071.Hex("#DCE2EC"),
                MenuStyle071.Hex("#E1E5EC99"),
                Border,
                TextPri,
                TextSec,
                14,
                true);
            var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null) lbl.alignment = TextAlignmentOptions.Center;
            return b;
        }

        public int MilestoneGuide(Menu080 sc, int x, int y, bool compact)
        {
            var progress = FounderGuide.Continuation(sc.Sim.State, DisplayText.Locale);
            if (progress.Count == 0) return 0;
            var width = 328;
            var height = compact ? 40 : 148;
            var card = GlassPanel(sc.Paper, x, y, width, height, Glass, Hairline, "FounderGuide");
            var label = !progress.GetBool("complete", false) ? sc.Tx("SIRADAKİ KİLOMETRE TAŞI", "NEXT MILESTONE") : sc.Tx("ŞİRKET GELİŞİMİ", "COMPANY PROGRESS");
            sc.Put(label, 14, 9, width - 94, 22, 11, TextSec, card);
            CompactToggle(sc, card, compact ? "GuideExpand" : "GuideCollapse", compact ? "+" : "−", () => GuidePreference(sc, compact ? "expanded" : "collapsed"), width - 70, 7);
            CompactToggle(sc, card, "GuideHide", "×", () => GuidePreference(sc, "hidden"), width - 38, 7);
            if (compact) return height;

            var rank = string.Format(sc.Tx("Seviye {0} · {1}", "Level {0} · {1}"), progress.GetInt("tier", 1), progress.GetString("title", ""));
            sc.ManagementMenu.BoardLine(sc, card, "GuideStepTitle", rank, 14, 34, width - 28, 24, 15, TextPri);
            var next = progress.GetDict("next");
            var route = next.GetString("route", "goals");
            var subtitle = progress.GetBool("complete", false) ? sc.Tx("Tüm şirket seviyeleri tamamlandı.", "All company levels completed.") : string.Format(sc.Tx("Sırada: {0}", "Next: {0}"), next.GetString("title", ""));
            sc.ManagementMenu.BoardLine(sc, card, "MilestoneGuideNext", subtitle, 14, 58, width - 28, 20, 13, Emerald);

            var lines = new List<string>();
            foreach (var rowObj in next.GetList("requirements"))
            {
                if (rowObj is Dictionary<string, object> row && !row.GetBool("met", false))
                    lines.Add(sc.Own(row.GetString("text", "")));
            }
            var liveText = lines.Count == 0 ? sc.Tx("Şirketini kendi yönünde büyüt.", "Grow your company your way.") : lines[0];
            if (lines.Count > 1)
            {
                var two = $"{lines[0]}  ·  {lines[1]}";
                if (two.Length <= 48) liveText = two;
            }
            sc.ManagementMenu.BoardLine(sc, card, "MilestoneGuideProgress", liveText, 14, 80, width - 28, 20, 12, TextSec);

            var destination = sc.ManagementMenu.MilestoneDestination(sc, route);
            var b = sc.Btn("GuideAction", destination + "   ›", () => sc.ManagementMenu.OpenMilestoneRoute(sc, route), 12, height - 42, width - 24, 32, true, card);
            MenuStyle071.ApplyButtonColors(b, Head, MenuStyle071.Hex("#3D7FE0"), Head, Head, HeadLip, OnPrimary, OnPrimary, 13, true);
            return height;
        }

        public void Onboarding(Menu080 sc)
        {
            if (sc.Building || sc.Quick.Active() || !string.IsNullOrEmpty(sc.ConfirmAction) || sc.Sim.Phase == 4 || sc.Sim.Phase == 7) return;
            if (sc.Data().GetDict("items").ContainsKey(sc.SelectedItem)) return;
            const int y = 68;
            if (sc.Sim.Phase == 5 && sc.Stage == "play")
                sc.Btn("GarageCall", string.Format(sc.Tx("{0} yayına hazır   ·   Lansmana geç", "{0} is ready   ·   Go to launch"), ProductPortfolioPanel.NameOf(sc, "booking")), () => sc.Garage.Open(sc), 430, 112, 420, 46, true);
            var mode = FounderGuide.Mode(sc.Sim.State);
            if (!sc.DisplayPrefsGuideVisible || mode == "hidden") return;
            var g = FounderGuide.Snapshot(sc.Sim.State);
            var copy = GuideCopy(sc, g);
            var compact = mode == "collapsed";
            var v = ProductJourney.Product(sc.Sim.State);
            if (g.GetString("id", "") == "complete")
            {
                var used = MilestoneGuide(sc, 20, y, compact);
                if (used > 0 && v.GetBool("available", false) && !compact)
                    ProductSummary(sc, sc.Paper.Find("FounderGuide") as RectTransform, v);
                return;
            }
            if (copy.Length < 3) return;
            var card = GlassPanel(sc.Paper, 20, y, 304, compact ? 40 : 156, Glass, Hairline, "FounderGuide");
            MenuStyle071.Icon(card, "milestones", 12, 11, 18, true);
            sc.Put($"{sc.Tx("Şirket rehberi", "Company guide")}   {g.GetInt("step", 1)} / 5", 36, 10, 180, 22, 12, TextSec, card);
            CompactToggle(sc, card, compact ? "GuideExpand" : "GuideCollapse", compact ? "+" : "−", () => GuidePreference(sc, compact ? "expanded" : "collapsed"), 232, 7);
            CompactToggle(sc, card, "GuideHide", "×", () => GuidePreference(sc, "hidden"), 264, 7);
            if (compact) return;

            sc.ManagementMenu.BoardLine(sc, card, "GuideStepTitle", copy[0], 14, 38, 276, 24, 16, TextPri);
            var desc = sc.Put(copy[1], 14, 64, 276, 44, 14, TextSec, card);
            desc.name = "GuideStepText";
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.overflowMode = TextOverflowModes.Ellipsis;

            var route = g.GetString("route", "jobs");
            var b = sc.Btn("GuideAction", copy[2], () => GuideAction(sc, route), 12, 114, 280, 32, true, card);
            MenuStyle071.ApplyButtonColors(b, Head, MenuStyle071.Hex("#3D7FE0"), Head, Head, HeadLip, OnPrimary, OnPrimary, 13, true);
            if (v.GetBool("available", false)) ProductSummary(sc, card, v);
        }

        /// <summary>A bad launch leaves a goal under the guide until it is reached or its days run out.</summary>
        private static void ComebackCard(Menu080 sc)
        {
            if (sc.Building || sc.Stage != "play" || sc.Sim.Phase != 8 || !string.IsNullOrEmpty(sc.ConfirmAction) || sc.Data().GetDict("items").ContainsKey(sc.SelectedItem)) return;
            var goal = Comeback.Urgent(sc.Sim.State);
            if (!goal.HasValue) return;
            var g = goal.Value;
            var y = sc.Paper.Find("FounderGuide") is RectTransform guide ? Mathf.RoundToInt(-guide.anchoredPosition.y + guide.sizeDelta.y) + 8 : 68;
            var card = GlassPanel(sc.Paper, 20, y, 328, 104, Glass, WarnEdge, "ComebackCard");
            sc.ManagementMenu.BoardLine(sc, card, "ComebackTitle", string.Format(sc.Tx("Toparlanma: {0}", "Comeback: {0}"), ProductPortfolioPanel.NameOf(sc, g.Product)), 14, 7, 300, 24, 15, TextPri);
            sc.ManagementMenu.BoardLine(sc, card, "ComebackText", string.Format(sc.Tx("Son puan {0}  ·  Hedef {1}  ·  {2}", "Last score {0}  ·  Goal {1}  ·  {2}"), g.Score, Comeback.Target,
                g.DaysLeft == 0 ? sc.Tx("Son gün", "Last day") : string.Format(sc.Tx("{0} iş günü kaldı", "{0} working days left"), g.DaysLeft)), 14, 32, 300, 22, 13, WarnInk);
            var pending = ProductStudio.HasPendingQa(sc.Sim.State);
            var b = sc.Btn("ComebackGo", (pending ? sc.Tx("Yayın gününü gör", "See the release day") : sc.Tx("Yeni sürümü hazırla", "Prepare the new version")) + "   ›", () => ProductStudioPanel.OpenFor(sc, g.Product), 12, 62, 304, 32, true, card);
            MenuStyle071.ApplyButtonColors(b, Head, MenuStyle071.Hex("#3D7FE0"), Head, Head, HeadLip, OnPrimary, OnPrimary, 13, true);
        }

        private static void ProductSummary(Menu080 sc, RectTransform card, Dictionary<string, object> v)
        {
            if (card == null) return;
            var y = Mathf.RoundToInt(card.sizeDelta.y);
            card.sizeDelta = new Vector2(card.sizeDelta.x, card.sizeDelta.y + 44f);
            var pid = sc.Sim.SelectedProduct();
            var fp = sc.Sim.FeaturePoints();
            var ver = fp >= 6 ? "v2.0" : (fp >= 3 ? "v1.5" : "v1.0");
            var versionText = $"{ProductPortfolioPanel.NameOf(sc, pid)}  {ver}";
            var logo = pid == "booking" && ProductSetup.Logo(sc, card, 14, y + 4, 21) ? 27 : 0;
            sc.ManagementMenu.BoardLine(sc, card, "ProductJourneyVersion", versionText, 14 + logo, y + 4, (int)card.sizeDelta.x - 84 - logo, 22, 12, TextSec);
            var count = sc.Put($"{fp} / 6", (int)card.sizeDelta.x - 70, y + 4, 56, 22, 12, Emerald, card);
            count.alignment = TextAlignmentOptions.Right;
            var segW = Mathf.FloorToInt((card.sizeDelta.x - 48f) / 6f);
            for (var i = 0; i < 6; i++)
            {
                var seg = UiHelpers.CreatePanel($"ProductJourneySeg{i}", card, i < fp ? MenuStyle071.Hex("#227A46") : Track);
                seg.GetComponent<Image>().raycastTarget = false;
                MenuStyle071.Place(seg, 14 + i * (segW + 4), y + 29, segW, 4);
            }
        }

        public void Draw(Menu080 sc)
        {
            var s = sc.Sim;
            if (sc.Quick.Active() || Notifications.Opened) return;
            if (s.Phase == 4 || s.Phase == 7 || s.Office.ContainsKey("night"))
            {
                var r = OfficeClock.NightInfo(s.State);
                var high = s.Phase == 4 || r.GetBool("waiting", false) || r.GetBool("acknowledged", false);
                NightPanel(sc, sc.Paper, 22, high ? 482 : 536, 1236);
                return;
            }
            if (s.Phase == 8 && s.Subscribers.GetBool("free_continue", false) && s.Office.ContainsKey("night_report") && !sc.Quick.Active())
            {
                NightPanel(sc, sc.Paper, 22, 482, 1236);
                return;
            }
            var quote = OfficeClock.OvertimeQuote(s.State);
            if (quote.GetBool("available", false) && !sc.Quick.Active())
            {
                var ob = sc.Btn("ReviewOvertime", $"{sc.Tx("Fazla mesai", "Overtime")}   ${quote.GetInt("premium", 0)}", () => sc.OfficeAction("overtime"), 1006, 102, 251, 36, false);
                MenuStyle071.ApplyButtonColors(ob, WarnBg, MenuStyle071.Hex("#EFE6CB"), WarnBg, WarnBg, WarnEdge, WarnInk, WarnInk, 13, true);
            }
            Onboarding(sc);
            ComebackCard(sc);
            var closing = s.Office.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(s.State) && (s.Phase == 0 || s.Phase == 1 || s.Phase == 2 || s.Phase == 8 || (s.Phase == 3 && !s.Product));
            if (s.Phase == 8 && closing && !sc.Quick.Active())
            {
                var rp = sc.Btn("ReviewPeriod", sc.Tx("Dönem özetini gör", "View period summary"), () => sc.Section(0), 1006, 144, 251, 36, false);
                MenuStyle071.ApplyButtonColors(rp, Glass, GlassSoft, Glass, Glass, Lip, TextPri, TextSec, 13, true);
            }
            if (!string.IsNullOrEmpty(s.Office.GetString("job", "")))
            {
                DrawJobPopup(sc);
                UpdateValues(sc);
                return;
            }
            if (!closing) return;
            var panel = GlassPanel(sc.Paper, 22, 548, 1236, 86, GlassSheet, Hairline, "OfficeDecisionBar");
            var (title, subtitle, actions) = Decisions(sc);
            if (!string.IsNullOrEmpty(title))
            {
                sc.Put(title, 19, 12, 530, 28, 18, TextPri, panel);
                sc.Put(subtitle, 19, 44, 530, 26, 13, TextSec, panel);
            }
            var width = Mathf.Min(328, Mathf.FloorToInt(662f / Mathf.Max(1, actions.Count)) - 9);
            for (var i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                var isPri = i == 0 && !a.Disabled;
                var b = sc.Btn(a.Id, a.Label, a.Callback, 1221 - (actions.Count - i) * (width + 9), 22, width, 40, isPri, panel);
                b.interactable = !a.Disabled;
                StylePopupActionButton(b, isPri, a.Id == "CancelJob");
            }
            UpdateValues(sc);
        }
    }
}
