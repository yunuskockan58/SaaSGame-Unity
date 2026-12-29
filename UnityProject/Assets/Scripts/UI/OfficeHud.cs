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
    /// Live office HUD capsule, clock, speed selector, dock bar, emergency strip,
    /// active job pill/pop-up, night report card, and founder onboarding guide.
    /// Translated from scripts/ui/office_hud.gd.
    /// </summary>
    public class OfficeHud
    {
        public static readonly Color Glass = MenuStyle071.Hex("#E0E7F0EB");
        public static readonly Color GlassSheet = MenuStyle071.Hex("#D8E0EAF5");
        public static readonly Color GlassSoft = MenuStyle071.Hex("#E5EBF2");
        public static readonly Color WorkInset = MenuStyle071.Hex("#CDD7E3");
        public static readonly Color Border = MenuStyle071.Hex("#B6C4D4");
        public static readonly Color Hairline = MenuStyle071.Hex("#9EB0C4");
        public static readonly Color Lip = MenuStyle071.Hex("#8D9FB3");
        public static readonly Color Head = MenuStyle071.Hex("#36537E");
        public static readonly Color HeadLip = MenuStyle071.Hex("#273E61");
        public static readonly Color OnPrimary = MenuStyle071.Hex("#F1F5F9");
        public static readonly Color TextPri = MenuStyle071.Hex("#1E293B");
        public static readonly Color TextSec = MenuStyle071.Hex("#475569");
        public static readonly Color Emerald = MenuStyle071.Hex("#14532D");
        public static readonly Color Amber = MenuStyle071.Hex("#78350F");
        public static readonly Color Coral = MenuStyle071.Hex("#881337");
        public static readonly Color Ice = MenuStyle071.Hex("#36537E");
        public static readonly Color DarkInk = MenuStyle071.Hex("#1E293B");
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
        public static readonly Color Track = MenuStyle071.Hex("#BDCAD8");
        public static readonly Color Fill = MenuStyle071.Hex("#3D6092");

        public RectTransform CloudInspector;
        public int LastThermalMinute = -1;
        public int StampedDay = -1;
        public TextMeshProUGUI CalendarStamp;
        public TextMeshProUGUI Watch;
        public TextMeshProUGUI Balance;
        public RectTransform Bar;
        public RectTransform PillBar;
        public TextMeshProUGUI PillRatio;
        public Image PillDot;
        public bool JobPopupOpen = false;
        public bool JobPopupPinned = false;
        public bool JobPopupFocusPending = false;
        public TextMeshProUGUI Detail;
        public TextMeshProUGUI Estimate;
        public TextMeshProUGUI Deadline;
        public TextMeshProUGUI Ratio;
        public NotificationCenter Notifications = new NotificationCenter();

        public bool NotificationsOpened
        {
            get => Notifications.Opened;
            set => Notifications.Opened = value;
        }

        public void ToggleNotifications(Menu080 sc) => Notifications.Toggle(sc);
        public void DrawDrawer(Menu080 sc) => Notifications.DrawDrawer(sc);

        public static RectTransform GlassPanel(Transform parent, float x, float y, float w, float h, Color fill, Color border, string name = "GlassPanel")
        {
            var rt = UiHelpers.CreatePanel(name, parent, fill);
            MenuStyle071.Place(rt, x, y, w, h);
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

        public void Top(Menu080 sc)
        {
            CloudInspector = null;
            LastThermalMinute = -1;
            Bar = null;
            PillBar = null;
            PillRatio = null;
            PillDot = null;
            var d = sc.Sim.Office;

            var band = GlassPanel(sc.Paper, 20, 10, 320, 40, Glass, Lip, "OfficeSummary");
            var cashBadge = GlassPanel(band, 6, 5, 134, 30, OkBg, OkEdge, "CashBadge");
            Balance = sc.ManagementMenu.BoardLine(sc, cashBadge, "Balance", $"${sc.Sim.Cash}", 6, 2, 122, 26, 20, Emerald);
            Balance.alignment = TextAlignmentOptions.Center;

            var flow = FinanceSummary.Day(sc.Sim.State, false);
            var trustVal = Mathf.Clamp(sc.Sim.Trust, 0, 100);
            var deltaTxt = $"{FinancePanel.SignedCash(flow.GetInt("net", 0))}  ·  {trustVal}%";
            sc.ManagementMenu.BoardLine(sc, band, "DailyNetTrust", deltaTxt, 146, 5, 166, 19, 12, flow.GetInt("net", 0) >= 0 ? Emerald : Coral);

            var trustTrack = UiHelpers.CreatePanel("TrustTrack", band, Track);
            MenuStyle071.Place(trustTrack, 148, 28, 162, 4);
            var trustColor = trustVal >= 70 ? MenuStyle071.Hex("#227A46") : (trustVal >= 40 ? MenuStyle071.Hex("#B47A16") : Danger);
            var trustFill = UiHelpers.CreatePanel("TrustFill", trustTrack, trustColor);
            MenuStyle071.Place(trustFill, 0, 0, 162f * (trustVal / 100f), 4);

            var clock = GlassPanel(sc.Paper, 792, 10, 234, 42, Glass, Lip, "OfficeClock");
            CalendarStamp = sc.Put("", 8, 2, 216, 15, 11, TextSec, clock);
            CalendarStamp.name = "OfficeCalendarDate";
            CalendarStamp.alignment = TextAlignmentOptions.Right;
            StampedDay = -1;
            Watch = sc.Put("", 8, 18, 216, 22, 16, TextPri, clock);
            Watch.alignment = TextAlignmentOptions.Right;

            var speeds = GlassPanel(sc.Paper, 1036, 12, 224, 36, Glass, Lip, "OfficeSpeeds");
            for (var i = 0; i < OfficeClock.Speeds.Count; i++)
            {
                var value = OfficeClock.Speeds[i];
                var activeSpd = d.GetInt("speed", 1) == value;
                var btn = sc.Btn($"Speed{value}", value == 0 ? "Ⅱ" : $"{value}×", () => sc.SetSpeed(value), 5 + 43 * i, 4, 40, 28, activeSpd, speeds);
                var img = btn.GetComponent<Image>();
                if (img != null) img.color = activeSpd ? Head : Color.clear;
                var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.color = activeSpd ? OnPrimary : TextSec;
                    lbl.fontSize = 12;
                }
                var waitingNight = d.ContainsKey("night") && OfficeClock.NightInfo(sc.Sim.State).GetBool("waiting", false);
                btn.interactable = !(sc.Building || sc.Sim.Phase == 4 || waitingNight);
            }

            if (!string.IsNullOrEmpty(sc.Toast) && !Notifications.Opened)
            {
                var msg = GlassPanel(sc.Paper, 390, 94, 500, 32, OkBg, OkEdge, "OfficeToastWrap");
                var tl = sc.ManagementMenu.BoardLine(sc, msg, "OfficeToast", sc.Toast, 14, 6, 472, 20, 13, Emerald);
                tl.alignment = TextAlignmentOptions.Center;
            }
            UpdateValues(sc);
        }

        public void Alerts(Menu080 sc)
        {
            if (sc.Building || !string.IsNullOrEmpty(sc.ConfirmAction)) return;
            Notifications.Draw(sc);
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
            MenuStyle071.Place(strip, stripX, 56, stripW, 30);

            if (hasCrisis) CrisisBanner.DrawHud(sc, strip, crisisW, crisis.GetDict("active"));
            if (!distress) return;

            var stage = snap.GetString("stage", "yellow");
            var text = stage switch
            {
                "yellow" => string.Format(sc.Tx("Sarı Alarm · Likidite Uyarısı · Gün {0}/{1}", "Yellow Alert · Liquidity Warning · Day {0}/{1}"), snap.GetInt("days_in_distress", 0), snap.GetInt("max_days", 25)),
                "orange" => string.Format(sc.Tx("Turuncu Alarm · Konkordato · Gün {0}/{1}", "Orange Alert · Insolvency Watch · Day {0}/{1}"), snap.GetInt("days_in_distress", 0), snap.GetInt("max_days", 25)),
                _ => string.Format(sc.Tx("Kırmızı Alarm · Son {0} İş Günü", "Red Alert · Final {0} Business Days"), Mathf.Max(1, snap.GetInt("days_remaining", 1))),
            };
            if (snap.GetList("warned_names").Count > 0) text += " · " + sc.Tx("İstifa Eşiğinde", "Resignation Risk");
            var btn = sc.Btn("InsolvencyHUDWarning", text, () => sc.ManagementMenu.OpenRoute(sc, "finance"), both ? crisisW + 8 : 0, 0, insolvW, 30, false, strip);
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = stage == "red" ? ErrBg : WarnBg;
            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.color = stage == "red" ? Coral : Amber;
                lbl.fontSize = 12;
            }
        }

        public void Dock(Menu080 sc)
        {
            (string id, string label, Action cb, string icon, int w)[] actions =
            {
                ("OfficeInfo", DisplayText.L("Yönetim [Tab]"), () => sc.ManagementMenu.SwitchTab(sc, 0), "jobs", 128),
                ("BuildHUD", DisplayText.L("İnşa [B]"), sc.ToggleBuild, "hammer", 94),
                ("CameraHUD", DisplayText.L("Kamera [V]"), sc.ToggleStudioCam, "camera", 108),
                ("HeatmapBtn", DisplayText.L("Isı/Gürültü [H]"), sc.ToggleHeatmap, "heatmap", 134),
                ("Pause", DisplayText.L("Ayarlar / Kayıt"), () => sc.Nav("pause"), "settings", 132),
            };
            var width = 12;
            foreach (var item in actions) width += item.w + 4;
            width += 2;
            var combinedW = width + 8 + 68;
            var dockX = Mathf.Clamp((1280f - combinedW) * 0.5f, 20f, 1260f - combinedW);
            var bar = GlassPanel(sc.Paper, dockX, 662, width, 46, Glass, Lip, "OfficeDock");
            var x = 6;
            foreach (var item in actions)
            {
                var activeBtn = (item.id == "CameraHUD" && sc.Walk) || (item.id == "HeatmapBtn" && sc.HeatmapEnabled);
                var b = sc.Btn(item.id, item.label, item.cb, x, 5, item.w, 36, activeBtn, bar);
                var img = b.GetComponent<Image>();
                if (img != null) img.color = activeBtn ? Head : Color.clear;
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.color = activeBtn ? OnPrimary : TextPri;
                    lbl.fontSize = 12;
                }
                x += item.w + 4;
            }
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
                if (capLbl != null) capLbl.text = string.Format(DisplayText.L("Yerel yuva: {0} · aktif klima: {1}"), live.GetInt("local_capacity", 0), live.GetInt("ac", 0));
            }
            var en = DisplayText.Locale == "en";
            if (day != StampedDay && CalendarStamp != null)
            {
                string[] dows = en
                    ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }
                    : new[] { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };
                var dow = dows[((day - 1) % 7 + 7) % 7];
                CalendarStamp.text = $"{dow}   {OfficeClock.DateText(day, en)}";
                StampedDay = day;
            }
            var lunch = t >= 720 && t < 780;
            var time = $"{t / 60:D2}:{t % 60:D2}";
            if (d.ContainsKey("night")) time += "   " + sc.Tx("Gece", "Night");
            else if (sc.Building || d.GetInt("speed", 1) == 0) time += "  Ⅱ";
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
                "product" => sc.Tx("Randevu ürünü", "Booking product"),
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
            var teamActive = false;
            if (sc.Crew != null && (job == "client" || job == "custom" || job == "product" || job == "contract"))
            {
                for (var i = 0; i < sc.Crew.Records.Count && i < sc.Crew.Members.Count; i++)
                {
                    if (sc.Crew.Members[i].Count > 0 && WorkingOnProject(sc, i)) { teamActive = true; break; }
                }
            }
            var activeWork = sc.Working || teamActive;

            if (PillBar != null) PillBar.sizeDelta = new Vector2(88f * p, 8f);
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
            else if (sc.SceneWork) state = sc.Tx("Masaya gidiyor", "Going to desk");
            if (lunch) state = sc.Tx("Öğle arası", "Lunch break");
            if (minute >= OfficeClock.CloseFor(sc.Sim.State)) state = sc.Tx("Paydos", "Closed");
            if (d.GetInt("speed", 1) == 0 || sc.Stage == "company") state = sc.Tx("Duraklatıldı", "Paused");

            if (Estimate != null) Estimate.text = "";
            if (Deadline != null) Deadline.text = "";
            if (job == "client" || job == "custom" || job == "product" || job == "contract")
            {
                var en = DisplayText.Locale == "en";
                state = $"{OfficeClock.StageName(sc.Sim.State, en)}  ·  {state}";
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
            sc.Btn("PinJobPopup", JobPopupPinned ? "📌" : sc.Tx("Sabitle", "Pin"), () => ToggleJobPin(sc), (int)(panel.sizeDelta.x - 100), 5, 62, 24, JobPopupPinned, header);
            sc.Btn("CloseJobPopup", "✕", () => CloseJobPopup(sc), (int)(panel.sizeDelta.x - 32), 5, 24, 24, false, header);

            var track = UiHelpers.CreatePanel("Track", panel, Track);
            MenuStyle071.Place(track, 12, 44, 352, 8);
            Bar = UiHelpers.CreatePanel("Bar", track, Fill);
            MenuStyle071.Place(Bar, 0, 0, 0, 8);
            Ratio = sc.Put("0%", 368, 39, 34, 18, 12, Head, panel);
            Ratio.alignment = TextAlignmentOptions.Right;
            Detail = sc.Put("", 12, 58, (int)(panel.sizeDelta.x - 24), 18, 12, TextPri, panel);
            Estimate = sc.Put("", 12, 78, (int)(panel.sizeDelta.x - 24), 18, 12, TextSec, panel);
            Deadline = sc.Put("", 12, 98, (int)(panel.sizeDelta.x - 24), 18, 12, Amber, panel);
        }

        public void DrawActiveJobPill(Menu080 sc)
        {
            if (string.IsNullOrEmpty(sc.Sim.Office.GetString("job", "")))
            {
                JobPopupOpen = false;
                JobPopupPinned = false;
                return;
            }
            var pill = GlassPanel(sc.Paper, 360, 12, 412, 36, Glass, Lip, "ActiveJobPill");
            sc.Btn("ActiveJobPillBtn", "", () => ToggleJobPopup(sc), 0, 0, 412, 36, false, pill);
            var dotRt = UiHelpers.CreatePanel("ActiveJobDot", pill, Fill);
            MenuStyle071.Place(dotRt, 13, 13, 10, 10);
            PillDot = dotRt.GetComponent<Image>();
            sc.Put(JobShortTitle(sc), 30, 8, 224, 20, 12, TextPri, pill);
            var track = UiHelpers.CreatePanel("PillTrack", pill, Track);
            MenuStyle071.Place(track, 260, 14, 88, 8);
            PillBar = UiHelpers.CreatePanel("PillBar", track, Fill);
            MenuStyle071.Place(PillBar, 0, 0, 0, 8);
            PillRatio = sc.Put("0%", 354, 8, 44, 20, 12, Head, pill);
            PillRatio.alignment = TextAlignmentOptions.Right;
            if (!(JobPopupOpen || JobPopupPinned)) return;

            var popY = sc.Paper.Find("EmergencyStrip") != null ? 92 : 54;
            var (_, _, actions) = Decisions(sc);
            var popH = actions.Count > 0 ? 166 : 128;
            var popup = GlassPanel(sc.Paper, 360, popY, 412, popH, GlassSheet, Hairline, "ActiveJobPopup");
            ProgressPanel(sc, popup);
            if (actions.Count == 0) return;
            var gap = 8;
            var btnW = Mathf.FloorToInt((388f - gap * (actions.Count - 1)) / Mathf.Max(1, actions.Count));
            for (var i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                var b = sc.Btn(a.Id, a.Label, a.Callback, 12 + i * (btnW + gap), 124, btnW, 30, i == 0 && a.Id != "CancelJob", popup);
                b.interactable = !a.Disabled;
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
                if (sc.SceneWork || sc.CoffeeTime > 0f)
                    actions.Add(("StopJob", sc.Tx("Ara ver", "Step away"), sc.PauseOrder, false));
                else
                    actions.Add(("DeskJob", sc.Tx("Masaya dön", "Resume at desk"), () => sc.StartSceneWork(sc.WorkingDesk), false));
            }
            else
            {
                switch (s.Phase)
                {
                    case 2:
                        title = sc.Tx("Teslim edildi   ·   +$", "Delivered   ·   +$") + s.Invoice;
                        subtitle = sc.Tx("Özel iş 3 sa · İptal %20 ($68) · Nakit yetmezse −5 güven", "Custom job 3 h · Cancel 20% ($68) · Shortfall costs 5 trust");
                        actions.Add(("CustomJob", sc.Tx("Özel iş   +$340", "Custom job   +$340"), () => sc.Order("custom"), false));
                        actions.Add(("ProductJob", sc.Tx("Randevu v1.0 geliştir   −$180", "Build Booking v1.0   −$180"), () => sc.Order("product"), s.Cash < 180));
                        break;
                    case 5:
                        title = sc.Tx("Randevu ürünün hazır", "Your booking product is ready");
                        subtitle = sc.Tx("Kurulum ödendi. İlk müşteri bekliyor.", "Setup paid. Your first customer is waiting.");
                        actions.Add(("Activate", sc.Tx("İlk aboneliği başlat   +$250", "Start first subscription   +$250"), () => sc.OfficeAction("activate"), false));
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
                            actions.Add(("NextDay", sc.Tx("Yeni iş gününe geç", "Next workday"), () => sc.OfficeAction("next"), false));
                        }
                        else if (sc.Evening)
                        {
                            title = sc.Tx("Gece nöbeti", "Night duty");
                            actions.Add(("BackDay", sc.Tx("Geri", "Back"), () => sc.OfficeAction("evening"), false));
                            actions.Add(("Off", sc.Tx("Nöbetsiz", "None"), () => sc.OfficeAction("off"), false));
                            actions.Add(("OnCall", sc.Tx("Kurucu", "Founder"), () => sc.OfficeAction("founder"), false));
                            actions.Add(("TechCall", sc.Tx("Uzman $90", "Expert $90"), () => sc.OfficeAction("tech"), !s.HasOnCallSpecialist() || s.Cash < 90));
                        }
                        else
                        {
                            title = $"{sc.Tx("Hizmet açık", "Service live")}   ·   {s.Load}/{s.Capacity}";
                            actions.Add(("TeamDay", sc.Tx("Nöbetsiz kapat", "Close without cover"), () => sc.OfficeAction("team"), false));
                            actions.Add(("Evening", sc.Tx("Nöbet", "On call"), () => sc.OfficeAction("evening"), false));
                            if (s.Backup < 2)
                                actions.Add(("Backup", s.Backup == 0 ? sc.Tx("Yedek $80", "Backup $80") : sc.Tx("Prova $65", "Drill $65"), () => sc.OfficeAction(s.Backup == 0 ? "backup" : "restore"), s.Cash < (s.Backup == 0 ? 80 : 65)));
                        }
                        break;
                    case 7:
                        var report = OfficeClock.NightInfo(s.State);
                        title = report.GetBool("waiting", false) ? sc.Tx("02:00 · Sunucu arızası", "02:00 · Server incident") : sc.Tx("Gece vardiyası", "Overnight coverage");
                        subtitle = NightMetrics(sc, report);
                        if (report.GetBool("waiting", false))
                            actions.Add(("Morning", sc.Tx("Onayla ve sürdür", "Acknowledge & resume"), () => sc.OfficeAction("morning"), false));
                        break;
                    case 4:
                        title = sc.Tx("Sabah raporu", "Morning report");
                        var mRep = OfficeClock.NightInfo(s.State);
                        subtitle = mRep.Count > 0 ? NightMetrics(sc, mRep) : string.Format(sc.Tx("Destek {0}   ·   Veri kaybı {1}   ·   Güven {2}%", "Tickets {0}   ·   Lost records {1}   ·   Trust {2}%"), s.Queue, s.Lost, s.Trust);
                        actions.Add(("TeamDay", sc.Tx("Ekibe dön", "Start team shift"), () => sc.OfficeAction("team"), false));
                        break;
                    case 8:
                        title = sc.Tx("Kurucu   ·   Görev seç", "Founder   ·   Select a task");
                        subtitle = string.Format(sc.Tx("Destek kuyruğu {0}   ·   Kalan kurucu saati {1}", "Open tickets {0}   ·   Founder hours left {1}"), s.Queue, s.Time);
                        actions.Add(("Support", sc.Tx("Destek", "Support"), () => sc.Order("support"), s.Queue == 0 || s.Time == 0));
                        actions.Add(("Feature", sc.Tx("Geliştir", "Develop"), () => sc.Order("feature"), s.FeaturePoints() >= 6 || s.Time == 0));
                        actions.Add(("NextDay", sc.Tx("Günü kapat", "Close day"), () => sc.OfficeAction("next"), false));
                        break;
                }
                if (sc.GettingUp) actions.Clear();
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
            sc.Put(title, 20, 9, width - 272, 35, 22, accent, card);
            var policyLine = legacy
                ? sc.Tx("Eski kayıt · Nöbet politikası ve bedeli kaydedilmemiş.", "Legacy save · Cover policy and fee were not recorded.")
                : $"{NightPolicy(sc, r)}{string.Format(sc.Tx("   ·   Sabit nöbet bedeli ${0}", "   ·   Fixed cover ${0}"), r.GetInt("fee", 0))}";
            sc.Put(policyLine, 20, 46, width - 280, 30, 16, TextPri, card);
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
                        sc.Put(numText, px, 107, Mathf.FloorToInt(cell) - 7, 29, 19, i == 0 ? accent : TextPri, card);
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
                sc.Btn(waiting ? "Morning" : "TeamDay", label, () => sc.OfficeAction(action), width - 251, 17, 231, 42, true, card);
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
            if (route == "shop")
            {
                if (!sc.Building) sc.ToggleBuild();
                sc.BuildCategory = 0;
                sc.ChooseTool("station");
            }
            else if (route == "team")
            {
                sc.ManagementMenu.Category = 0;
                sc.Section(3);
            }
            else
            {
                sc.Section(0);
            }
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
            sc.Btn(compact ? "GuideExpand" : "GuideCollapse", compact ? "+" : "−", () => GuidePreference(sc, compact ? "expanded" : "collapsed"), width - 70, 7, 28, 26, false, card);
            sc.Btn("GuideHide", "×", () => GuidePreference(sc, "hidden"), width - 38, 7, 28, 26, false, card);
            if (compact) return height;
            var rank = string.Format(sc.Tx("Seviye {0} · {1}", "Level {0} · {1}"), progress.GetInt("tier", 1), progress.GetString("title", ""));
            sc.ManagementMenu.BoardLine(sc, card, "GuideStepTitle", rank, 14, 34, width - 28, 24, 15, TextPri);
            var next = progress.GetDict("next");
            var route = next.GetString("route", "goals");
            var subtitle = progress.GetBool("complete", false) ? sc.Tx("Tüm şirket seviyeleri tamamlandı.", "All company levels completed.") : string.Format(sc.Tx("Sırada: {0}", "Next: {0}"), next.GetString("title", ""));
            sc.ManagementMenu.BoardLine(sc, card, "MilestoneGuideNext", subtitle, 14, 58, width - 28, 20, 13, Emerald);
            var destination = sc.ManagementMenu.MilestoneDestination(sc, route);
            sc.Btn("GuideAction", destination + "   ›", () => sc.ManagementMenu.OpenMilestoneRoute(sc, route), 12, height - 42, width - 24, 32, true, card);
            return height;
        }

        public void Onboarding(Menu080 sc)
        {
            if (sc.Building || sc.Quick.Active() || !string.IsNullOrEmpty(sc.ConfirmAction) || sc.Sim.Phase == 4 || sc.Sim.Phase == 7) return;
            var y = sc.Paper.Find("EmergencyStrip") != null ? 96 : 88;
            if (StartingScenarios.Active(sc.Sim.State))
            {
                ScenarioPanel.Hud(sc, y);
                return;
            }
            var mode = FounderGuide.Mode(sc.Sim.State);
            if (!sc.DisplayPrefsGuideVisible || mode == "hidden") return;
            var g = FounderGuide.Snapshot(sc.Sim.State);
            var compact = mode == "collapsed";
            if (g.GetString("id", "") == "complete")
            {
                MilestoneGuide(sc, 20, y, compact);
                return;
            }
            var card = GlassPanel(sc.Paper, 20, y, 304, compact ? 40 : 156, Glass, Hairline, "FounderGuide");
            sc.Put($"{sc.Tx("Şirket rehberi", "Company guide")}   {g.GetInt("step", 1)} / 5", 36, 10, 180, 22, 12, TextSec, card);
            sc.Btn(compact ? "GuideExpand" : "GuideCollapse", compact ? "+" : "−", () => GuidePreference(sc, compact ? "expanded" : "collapsed"), 232, 7, 28, 26, false, card);
            sc.Btn("GuideHide", "×", () => GuidePreference(sc, "hidden"), 264, 7, 28, 26, false, card);
            if (compact) return;
            sc.ManagementMenu.BoardLine(sc, card, "GuideStepTitle", g.GetString("id", ""), 14, 38, 276, 24, 16, TextPri);
            sc.Btn("GuideAction", sc.Tx("Devam et", "Continue"), () => GuideAction(sc, g.GetString("route", "jobs")), 12, 114, 280, 32, true, card);
        }

        public void Draw(Menu080 sc)
        {
            var s = sc.Sim;
            if (sc.Quick.Active() || Notifications.Opened) return;
            if (s.Phase == 4 || s.Phase == 7 || s.Office.ContainsKey("night"))
            {
                var r = OfficeClock.NightInfo(s.State);
                var high = s.Phase == 4 || r.GetBool("waiting", false) || r.GetBool("acknowledged", false);
                NightPanel(sc, sc.Paper, 22, high ? 492 : 546, 1236);
                return;
            }
            var quote = OfficeClock.OvertimeQuote(s.State);
            if (quote.GetBool("available", false))
            {
                sc.Btn("ReviewOvertime", $"{sc.Tx("Fazla mesai", "Overtime")}   ${quote.GetInt("premium", 0)}", () => sc.OfficeAction("overtime"), 1006, 102, 251, 36, false);
            }
            Onboarding(sc);
            var closing = s.Office.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(s.State) && (s.Phase == 0 || s.Phase == 1 || s.Phase == 2 || s.Phase == 8 || (s.Phase == 3 && !s.Product));
            if (s.Phase == 8 && closing)
                sc.Btn("ReviewPeriod", sc.Tx("Dönem özetini gör", "View period summary"), () => sc.Section(0), 1006, 144, 251, 36, false);
            if (!string.IsNullOrEmpty(s.Office.GetString("job", "")))
            {
                DrawActiveJobPill(sc);
                UpdateValues(sc);
                return;
            }
            if (!closing) return;
            var panel = GlassPanel(sc.Paper, 22, 562, 1236, 86, GlassSheet, Hairline, "OfficeDecisionBar");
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
                var b = sc.Btn(a.Id, a.Label, a.Callback, 1221 - (actions.Count - i) * (width + 9), 22, width, 40, i == 0 && !a.Disabled, panel);
                b.interactable = !a.Disabled;
            }
            UpdateValues(sc);
        }
    }
}
