using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Office;

namespace SaaSGame.UI
{
    /// <summary>
    /// The first, small launch: the founder alone, a countdown, one decision and a result.
    /// It plays over the live office and only calls the same two steps the plain buttons used to: Activate and CapacityDecision.
    /// </summary>
    public sealed class GarageLaunch
    {
        public enum Step { None, Ready, Count, Wave, Decide, After, Result }

        public const string Panel = "GarageLaunchOverlay";
        private const float BeatSeconds = 0.9f;
        private const float WaveSeconds = 5f;
        private const float DecideSeconds = 15f;
        private const float AfterSeconds = 3.6f;
        // Shown to the player only: one customer is a business with dozens of people. Money and capacity count businesses.
        private const int FirstUsers = 38;
        private const int SecondUsers = 71;

        public Step Now { get; private set; }
        private Shift _sim, _offered;
        private float _time;
        private int _beat, _spoken;
        private bool _rented, _timedOut;
        private Dictionary<string, object> _view;
        private TextMeshProUGUI _big, _users, _load, _clock;
        private RectTransform _loadFill, _clockFill;

        public bool Active(Menu080 sc) => Now != Step.None && _sim == sc.Sim;

        public void Open(Menu080 sc)
        {
            if (sc.Sim.Phase != 5 || sc.Stage != "play" || sc.LaunchPending() || sc.EventPending()) return;
            Begin(sc, Step.Ready);
        }

        /// <summary>The finished product asks for its launch once, as soon as the founder is free. Later it waits behind a button.</summary>
        public bool Offer(Menu080 sc)
        {
            if (_offered == sc.Sim || sc.Sim.Phase != 5 || sc.Stage != "play" || sc.Building || sc.SceneWork || sc.GettingUp || sc.Quick.Active()) return false;
            Open(sc);
            return Active(sc);
        }

        /// <summary>A game saved in the middle of the launch continues at the decision.</summary>
        public bool Resume(Menu080 sc)
        {
            if (sc.Stage != "play" || sc.Sim.Phase != 6 || ProductPortfolio.Pending(sc.Sim.State).Count == 0) return false;
            Begin(sc, Step.Decide);
            return true;
        }

        private void Begin(Menu080 sc, Step step)
        {
            if (sc.Building) sc.ToggleBuild();
            if (sc.Walk) sc.ToggleStudioCam();
            sc.OfficeHudRef.NotificationsOpened = false;
            sc.Quick.Clear();
            sc.SelectedItem = "";
            sc.StopDesk();
            _sim = _offered = sc.Sim;
            _rented = _timedOut = false;
            _view = sc.Orbit.SnapshotState();
            if (sc.Person != null)
            {
                // The founder turns to the camera; the camera comes closer and leaves room for the panel below.
                sc.Person.transform.rotation = Quaternion.Euler(0f, sc.Orbit.TargetYaw * Mathf.Rad2Deg - 12f, 0f);
                sc.Orbit.TargetCenter = sc.Person.transform.position + Vector3.up * 0.35f;
                sc.Orbit.TargetSize = 2.6f;
                sc.Orbit.TargetPitch = 28f * Mathf.Deg2Rad;
            }
            Go(sc, step);
        }

        private void Go(Menu080 sc, Step step)
        {
            Now = step;
            _time = 0f;
            _beat = _spoken = 0;
            switch (step)
            {
                case Step.Count:
                    Gesture(sc, CrewAct.CrossArms, BeatSeconds * 3f);
                    break;
                case Step.Wave:
                    _sim.Activate(true);
                    sc.OfficeAudioRef?.Cue("payment");
                    Gesture(sc, CrewAct.Cheer, 3.2f);
                    break;
                case Step.Decide:
                    sc.OfficeAudioRef?.Cue("fault");
                    Gesture(sc, CrewAct.Think, DecideSeconds);
                    break;
                case Step.After:
                    if (_rented) sc.OfficeAudioRef?.Cue("payment");
                    Gesture(sc, _rented ? CrewAct.Cheer : _timedOut ? CrewAct.HoldHead : CrewAct.Phone, AfterSeconds);
                    break;
            }
            sc.Refresh();
        }

        private static void Gesture(Menu080 sc, CrewAct act, float seconds) => FounderGesture.Play(sc.FounderMesh, act, seconds);

        /// <summary>Jumps over the show, never over the decision.</summary>
        public void Skip(Menu080 sc)
        {
            if (Now == Step.Ready || Now == Step.Count) _sim.Activate(true);
            if (Now == Step.Ready || Now == Step.Count || Now == Step.Wave) Go(sc, Step.Decide);
            else if (Now == Step.After) Go(sc, Step.Result);
        }

        public void Publish(Menu080 sc)
        {
            if (Now == Step.Ready) Go(sc, Step.Count);
        }

        public void Decide(Menu080 sc, bool rent)
        {
            if (Now != Step.Decide || rent && _sim.Cash < 120) return;
            _sim.CapacityDecision(rent);
            _rented = rent;
            Go(sc, Step.After);
        }

        /// <summary>Back to the office: before the launch it can wait, after it the report is read.</summary>
        public void Close(Menu080 sc)
        {
            if (Now != Step.Ready && Now != Step.Result) return;
            var done = Now == Step.Result;
            Now = Step.None;
            if (_view != null && _view.TryGetValue("center", out var raw) && raw is Vector3 center)
            {
                sc.Orbit.TargetCenter = center;
                sc.Orbit.TargetPitch = (float)_view.GetDouble("pitch", sc.Orbit.TargetPitch);
                sc.Orbit.TargetSize = (float)_view.GetDouble("size", sc.Orbit.TargetSize);
            }
            if (done) sc.ContinueLaunch();
            else sc.Refresh();
        }

        public void Keys(Menu080 sc)
        {
            if (Input.GetKeyDown(KeyCode.Escape) && Now == Step.Ready) { Close(sc); return; }
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter) && !Input.GetKeyDown(KeyCode.Space)) return;
            if (Now == Step.Ready) Publish(sc);
            else if (Now == Step.Result) Close(sc);
        }

        public void Tick(Menu080 sc, float delta)
        {
            if (sc.Paper != null && sc.Paper.Find(Panel) == null) sc.Refresh();
            if (sc.IsoCamera != null) sc.Orbit.Tick(sc.IsoCamera, delta, sc.Data());
            if (sc.FounderAnimator != null) sc.FounderAnimator.speed = 1f;
            _time += Mathf.Min(delta, 0.1f);
            switch (Now)
            {
                case Step.Count:
                    var beat = Mathf.FloorToInt(_time / BeatSeconds);
                    if (beat >= 3) { Go(sc, Step.Wave); return; }
                    if (beat != _beat || _spoken == 0)
                    {
                        _beat = beat;
                        _spoken = 1;
                        sc.OfficeAudioRef?.Cue("place");
                    }
                    break;
                case Step.Wave:
                    if (_time >= WaveSeconds) { Go(sc, Step.Decide); return; }
                    var said = Mathf.Clamp(Mathf.FloorToInt((_time - 0.6f) / 1.3f) + 1, 0, 3);
                    if (said != _spoken) { _spoken = said; sc.Refresh(); }
                    break;
                case Step.Decide:
                    if (_time >= DecideSeconds) { _timedOut = true; Decide(sc, false); return; }
                    break;
                case Step.After:
                    if (_time >= AfterSeconds) { Go(sc, Step.Result); return; }
                    break;
            }
            Live();
        }

        /// <summary>Jumps to a moment of the show; used for screenshots.</summary>
        public void Preview(Menu080 sc, Step step, float time, bool rented = false)
        {
            if (Now == Step.Ready && step >= Step.Wave || Now == Step.Count) _sim.Activate(true);
            if (step >= Step.After && _sim.Phase == 6) _sim.CapacityDecision(rented);
            _rented = rented;
            Now = step;
            _time = time;
            _beat = Mathf.FloorToInt(time / BeatSeconds);
            _spoken = step == Step.Wave ? 3 : 0;
            sc.Refresh();
        }

        private int Users()
        {
            switch (Now)
            {
                case Step.Ready:
                case Step.Count: return 0;
                case Step.Wave: return Mathf.RoundToInt(FirstUsers * Mathf.SmoothStep(0f, 1f, _time / (WaveSeconds - 0.8f)));
                case Step.Decide: return FirstUsers;
                case Step.After: return _rented ? Mathf.RoundToInt(Mathf.Lerp(FirstUsers, SecondUsers, Mathf.SmoothStep(0f, 1f, _time / 2.4f))) : FirstUsers;
                default: return _rented ? SecondUsers : FirstUsers;
            }
        }

        /// <summary>Moves numbers and bars every frame without rebuilding the page.</summary>
        private void Live()
        {
            if (_big != null)
            {
                _big.text = (3 - Mathf.Clamp(_beat, 0, 2)).ToString();
                _big.rectTransform.localScale = Vector3.one * (1.25f - 0.35f * Mathf.Clamp01(_time / BeatSeconds - _beat));
            }
            var users = Users();
            if (_users != null) _users.text = users.ToString();
            // One rented slot doubles the room, so the same users fill less of it at first.
            var load = Mathf.Clamp01(users / (float)(Now >= Step.After && _rented ? SecondUsers : FirstUsers));
            if (_load != null) _load.text = DisplayText.Locale == "tr" ? $"%{Mathf.RoundToInt(load * 100f)}" : $"{Mathf.RoundToInt(load * 100f)}%";
            if (_loadFill != null)
            {
                _loadFill.sizeDelta = new Vector2(220f * load, 10f);
                _loadFill.GetComponent<Image>().color = load > 0.95f ? MenuStyle071.Danger : load > 0.7f ? MenuStyle071.Hex("#D08A1E") : MenuStyle071.Hex("#227A46");
            }
            if (_clockFill != null) _clockFill.sizeDelta = new Vector2(752f * Mathf.Clamp01(1f - _time / DecideSeconds), 6f);
            if (_clock != null) _clock.text = Mathf.CeilToInt(Mathf.Max(0f, DecideSeconds - _time)).ToString();
        }

        internal static string[] Voices(Menu080 sc, string theme) => theme switch
        {
            "table" => new[] { sc.Tx("“Akşam için iki masa geldi bile!”", "“Two tables booked for tonight already!”"), sc.Tx("“Telefon sustu, servise bakabiliyorum.”", "“The phone went quiet, I can serve.”"), sc.Tx("“Pazar günü doldu.”", "“Sunday is full.”") },
            "clinic" => new[] { sc.Tx("“Hastalar saatini kendi seçiyor.”", "“Patients pick their own time.”"), sc.Tx("“Sekreterim ilk kez çay içti.”", "“My secretary finally had a tea break.”"), sc.Tx("“Yarınki liste hazır.”", "“Tomorrow's list is ready.”") },
            "gym" => new[] { sc.Tx("“Üyeler telefondan yeniliyor.”", "“Members renew from their phone.”"), sc.Tx("“Akşam dersi doldu!”", "“The evening class is full!”"), sc.Tx("“Kim gelmiş, tek bakışta görüyorum.”", "“I see who came at a glance.”") },
            _ => new[] { sc.Tx("“İlk randevu düştü!”", "“First appointment came in!”"), sc.Tx("“Deftere yazmayı bıraktım.”", "“I stopped writing in the notebook.”"), sc.Tx("“Cumartesi doldu bile.”", "“Saturday is already full.”") },
        };

        public void Draw(Menu080 sc)
        {
            if (sc.Paper == null) return;
            _big = _users = _load = _clock = null;
            _loadFill = _clockFill = null;
            // The office is the stage: everything else steps aside for a minute.
            foreach (Transform other in sc.Paper) other.gameObject.SetActive(false);
            var guard = UiHelpers.CreatePanel(Panel, sc.Paper, MenuStyle071.Hex("#1F243000"));
            MenuStyle071.Place(guard, 0, 0, 1280, 720);
            var name = ProductPortfolioPanel.NameOf(sc, "booking");

            if (Now == Step.Result) { Report(sc, guard, name); return; }

            var bar = MenuStyle071.Surface(guard, 240, 506, 800, 184);
            bar.name = "GarageLaunchBar";
            var left = ProductSetup.Logo(sc, bar, 24, 20, 56) ? 96 : 24;
            TextMeshProUGUI Line(string id, string text, float x, float y, float w, float h, int size, Color color)
                => sc.ManagementMenu.BoardLine(sc, bar, id, text, x, y, w, h, size, color);

            switch (Now)
            {
                case Step.Ready:
                    Line("GarageTitle", string.Format(sc.Tx("{0} yayına hazır", "{0} is ready to launch"), name), left, 16, 680, 38, 28, MenuStyle071.Ink);
                    Line("GarageText", sc.Tx("Sen, bir bilgisayar ve seni bekleyen ilk işletme. Yayınlayınca $250 kasaya girer.", "You, one computer and your first business waiting. Publishing brings in $250."), left, 56, 680, 28, 17, MenuStyle071.Muted);
                    sc.Btn("GarageLater", sc.Tx("Sonra", "Later"), () => Close(sc), 24, 112, 130, 52, false, bar);
                    sc.Btn("GarageSkip", sc.Tx("Hızlı geç", "Skip the show"), () => Skip(sc), 166, 112, 170, 52, false, bar);
                    sc.Btn("GaragePublish", sc.Tx("Yayınla", "Publish"), () => Publish(sc), 480, 112, 296, 52, true, bar);
                    break;
                case Step.Count:
                    var disc = MenuStyle071.Surface(guard, 830, 150, 200, 200, MenuStyle071.Accent);
                    disc.name = "GarageCount";
                    _big = sc.Put("3", 0, 0, 200, 200, 130, Color.white, disc);
                    _big.alignment = TextAlignmentOptions.Center;
                    _big.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    _big.rectTransform.anchoredPosition = new Vector2(100f, -100f);
                    Line("GarageTitle", string.Format(sc.Tx("{0} yayına çıkıyor…", "{0} is going live…"), name), left, 16, 680, 38, 28, MenuStyle071.Ink);
                    Line("GarageText", sc.Tx("Son kontroller yapıldı. Derin bir nefes al.", "Last checks are done. Take a deep breath."), left, 56, 680, 28, 17, MenuStyle071.Muted);
                    sc.Btn("GarageSkip", sc.Tx("Hızlı geç", "Skip the show"), () => Skip(sc), 24, 112, 170, 52, false, bar);
                    break;
                case Step.Wave:
                    Line("GarageTitle", string.Format(sc.Tx("{0} yayında!", "{0} is live!"), name), left, 16, 680, 38, 28, MenuStyle071.Lime);
                    Line("GarageText", sc.Tx("İlk işletme 250 dolar ödedi, çalışanları ve müşterileri giriş yapıyor.", "The first business paid 250 dollars; its people are signing in."), left, 56, 680, 28, 17, MenuStyle071.Muted);
                    Meters(sc, bar, 24);
                    sc.Btn("GarageSkip", sc.Tx("Hızlı geç", "Skip the show"), () => Skip(sc), 606, 112, 170, 52, false, bar);
                    var voices = Voices(sc, (ProductIdentity.Read(sc.Sim.State) ?? new Dictionary<string, object>()).GetString("theme", ""));
                    for (var i = 0; i < Mathf.Min(_spoken, voices.Length); i++)
                    {
                        var bubble = MenuStyle071.Surface(guard, i == 1 ? 96 : 800, 150 + i * 92, 380, 58);
                        bubble.name = "GarageVoice" + i;
                        sc.ManagementMenu.BoardLine(sc, bubble, "GarageVoiceText" + i, voices[i], 16, 17, 348, 30, 18, MenuStyle071.Ink);
                    }
                    break;
                case Step.Decide:
                    Line("GarageTitle", sc.Tx("Sunucu doldu, ikinci işletme kapıda!", "The server is full and a second business is waiting!"), left, 16, 620, 38, 26, MenuStyle071.Ink);
                    Line("GarageText", sc.Tx("Yer kiralarsan hemen girer. Kiralamazsan sırada bekler, ilk müşterin etkilenmez.", "Rent room and they join now. Otherwise they wait; your first customer is not affected."), left, 56, 680, 28, 17, MenuStyle071.Muted);
                    _clock = Line("GarageClock", "", 730, 16, 46, 38, 26, MenuStyle071.Gold);
                    _clock.alignment = TextAlignmentOptions.Right;
                    var track = UiHelpers.CreatePanel("GarageClockTrack", bar, MenuStyle071.Track);
                    MenuStyle071.Place(track, 24, 93, 752, 6);
                    _clockFill = UiHelpers.CreatePanel("GarageClockFill", track, MenuStyle071.Fill);
                    MenuStyle071.Place(_clockFill, 0, 0, 752, 6);
                    sc.Btn("GarageWait", sc.Tx("Sırada beklesin", "Let them wait"), () => Decide(sc, false), 24, 114, 300, 52, false, bar);
                    var rent = sc.Btn("GarageRent", sc.Tx("Yer kirala   −$120, hemen +$160", "Rent room   −$120, +$160 now"), () => Decide(sc, true), 336, 114, 440, 52, true, bar);
                    rent.interactable = _sim.Cash >= 120;
                    break;
                case Step.After:
                    Line("GarageTitle", _rented ? sc.Tx("İkinci işletme de içeride!", "The second business is in too!")
                        : _timedOut ? sc.Tx("Karar yetişmedi, ikinci işletme sırada bekliyor.", "Time ran out; the second business is waiting.")
                        : sc.Tx("İkinci işletmeyi arayıp sıraya aldın.", "You called the second business and put them in line."), left, 16, 680, 38, 26, _rented ? MenuStyle071.Lime : MenuStyle071.Ink);
                    Line("GarageText", _rented ? sc.Tx("Kiralık yer açıldı, $160 daha kasaya girdi.", "The rented room is open and $160 more came in.")
                        : sc.Tx("Ek masraf yok. İlk müşterin sorunsuz kullanıyor.", "No extra cost. Your first customer is running fine."), left, 56, 680, 28, 17, MenuStyle071.Muted);
                    Meters(sc, bar, 24);
                    sc.Btn("GarageSkip", sc.Tx("Sonuca geç", "See the result"), () => Skip(sc), 606, 112, 170, 52, false, bar);
                    break;
            }
            Live();
        }

        private void Meters(Menu080 sc, Transform bar, float x)
        {
            _users = sc.ManagementMenu.BoardLine(sc, bar, "GarageUsers", "0", x, 104, 92, 46, 40, MenuStyle071.Ink);
            sc.ManagementMenu.BoardLine(sc, bar, "GarageUsersLabel", sc.Tx("kullanıcı", "users"), x, 150, 120, 24, 15, MenuStyle071.Muted);
            sc.ManagementMenu.BoardLine(sc, bar, "GarageLoadLabel", sc.Tx("Sunucu doluluğu", "Server load"), x + 156, 112, 150, 24, 15, MenuStyle071.Muted);
            _load = sc.ManagementMenu.BoardLine(sc, bar, "GarageLoad", "", x + 306, 112, 70, 24, 16, MenuStyle071.Ink);
            _load.alignment = TextAlignmentOptions.Right;
            var track = UiHelpers.CreatePanel("GarageLoadTrack", bar, MenuStyle071.Track);
            MenuStyle071.Place(track, x + 156, 144, 220, 10);
            _loadFill = UiHelpers.CreatePanel("GarageLoadFill", track, MenuStyle071.Fill);
            MenuStyle071.Place(_loadFill, 0, 0, 0, 10);
        }

        private void Report(Menu080 sc, RectTransform guard, string name)
        {
            guard.GetComponent<Image>().color = MenuStyle071.Hex("#1F243040");
            var card = MenuStyle071.Surface(guard, 270, 96, 740, 528);
            card.name = "GarageLaunchReport";
            void Line(string id, string text, float x, float y, float w, float h, int size, Color color, Transform parent = null)
                => sc.ManagementMenu.BoardLine(sc, parent ?? card, id, text, x, y, w, h, size, color);

            var report = ProductPortfolio.Pending(sc.Sim.State);
            var left = ProductSetup.Logo(sc, card, 28, 26, 64) ? 110 : 28;
            Line("GarageKicker", string.Format(sc.Tx("GARAJ LANSMANI   ·   {0}. gün", "GARAGE LAUNCH   ·   Day {0}"), report.GetInt("day", 1)), left, 24, 600, 26, 15, MenuStyle071.Accent);
            Line("GarageName", name + "  v1.0", left, 50, 600, 44, 32, MenuStyle071.Ink);

            var facts = new[]
            {
                (_rented ? "2" : "1", sc.Tx("müşteri işletme", _rented ? "business customers" : "business customer"), MenuStyle071.Ink),
                (Users().ToString(), sc.Tx("kullanıcı", "users"), MenuStyle071.Ink),
                (_rented ? "+$290" : "+$250", sc.Tx("lansmandan kalan", "left from the launch"), MenuStyle071.Lime),
                (report.GetInt("score", 0) + " / 100", sc.Tx("lansman puanı", "launch score"), MenuStyle071.Accent),
            };
            for (var i = 0; i < facts.Length; i++)
            {
                var tile = MenuStyle071.Surface(card, 28 + i * 173, 116, 165, 84, MenuStyle071.WorkInset);
                Line("GarageFact" + i, facts[i].Item1, 12, 9, 141, 40, 27, facts[i].Item3, tile);
                Line("GarageFactLabel" + i, facts[i].Item2, 12, 50, 141, 25, 15, MenuStyle071.Muted, tile);
            }
            Line("GarageMoney", _rented ? sc.Tx("$250 ilk müşteri  −  $120 kiralık yer  +  $160 ikinci müşteri", "$250 first customer  −  $120 rented room  +  $160 second customer")
                : sc.Tx("$250 ilk müşteri  ·  ikinci işletme sırada bekliyor", "$250 first customer  ·  the second business is waiting"), 28, 210, 684, 26, 16, MenuStyle071.Muted);

            Line("GarageVoicesTitle", sc.Tx("Müşteriler ne diyor?", "What customers say"), 28, 250, 684, 30, 19, MenuStyle071.Ink);
            var comments = report.GetList("comments");
            for (var i = 0; i < Mathf.Min(3, comments.Count); i++)
                if (comments[i] is Dictionary<string, object> said)
                    Line("GarageComment" + i, sc.Tx(said.GetString("tr", ""), said.GetString("en", "")), 28, 284 + i * 32, 684, 28, 16, MenuStyle071.Muted);

            var bonus = report.GetBool("bonus", false);
            Line("GarageBonus", bonus ? sc.Tx("İyi bir başlangıç: sonraki iş günü bir işletme daha kendiliğinden başvuracak.", "A good start: one more business will apply on the next working day.")
                : sc.Tx("Puan 80'in altında kaldı: bu kez ek başvuru yok. Sonraki sürümde tekrar denersin.", "The score stayed below 80: no extra lead this time. Try again with the next version."), 28, 392, 684, 30, 17, bonus ? MenuStyle071.Lime : MenuStyle071.Gold);
            sc.Btn("GarageDone", sc.Tx("Ofise dön", "Back to the office"), () => Close(sc), 452, 452, 260, 52, true, card);
        }
    }
}
