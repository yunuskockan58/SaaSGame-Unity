using System.Collections.Generic;
using System.Linq;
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
    /// The launch day of a new version or product: the team gathers, the servers fill up and three decisions come.
    /// The rules live in <see cref="LaunchDay"/>; this class only tells them.
    /// </summary>
    public sealed class BigLaunch
    {
        public enum Step { None, Ready, Count, Wave, Decide, After, Result }

        public const string Panel = "BigLaunchOverlay";
        private const float BeatSeconds = 0.9f;
        private const float WaveSeconds = 4.6f;
        private const float DecideSeconds = 20f;
        private const float AfterSeconds = 3.4f;

        public Step Now { get; private set; }
        private readonly LaunchCrew _crew = new LaunchCrew();
        private Shift _sim;
        private float _time, _fromUsers, _toUsers, _fromLoad, _toLoad;
        private int _beat, _spoken;
        private string _moment = "", _resumeDesk;
        private Dictionary<string, object> _view;
        private TextMeshProUGUI _big, _users, _load, _clock;
        private RectTransform _loadFill, _clockFill;

        public bool Active(Menu080 sc) => Now != Step.None && _sim == sc.Sim;

        /// <summary>A launch is due and starts with the next frame.</summary>
        public bool Waiting(Menu080 sc) => LaunchDay.IsBig(ProductPortfolio.Pending(sc.Sim.State));

        /// <summary>Starts a waiting launch; one that was saved halfway continues at its next decision.</summary>
        public bool Offer(Menu080 sc)
        {
            if (sc.Stage != "play" && sc.Stage != "company" || !Waiting(sc) || sc.EventPending() || !LaunchDay.Begin(sc.Sim.State)) return false;
            if (sc.Building) sc.ToggleBuild();
            if (sc.Stage == "company") sc.Nav("play");
            if (sc.Walk) sc.ToggleStudioCam();
            sc.OfficeHudRef.NotificationsOpened = false;
            sc.Quick.Clear();
            sc.SelectedItem = "";
            _sim = sc.Sim;
            _resumeDesk = sc.SceneWork || sc.ApproachingDesk != "" ? sc.WorkingDesk : null;
            sc.StopDesk();
            _view = sc.Orbit.SnapshotState();
            if (sc.Person != null)
            {
                _crew.Gather(sc.Crew, sc.Person, sc.FounderAnimator, sc.Data(), sc.Orbit.TargetYaw * Mathf.Rad2Deg - 8f);
                Look(sc, _crew.Centre + Vector3.up * 0.2f, _crew.TeamSize > 2 ? 3.7f : 3.2f);
            }
            _fromUsers = _toUsers = Users(Decided());
            _fromLoad = _toLoad = 0f;
            var next = LaunchDay.Next(_sim.State);
            Go(sc, next == "" ? Step.Result : Decided() > 0 ? Step.Decide : Step.Ready);
            return true;
        }

        private static void Look(Menu080 sc, Vector3 at, float size)
        {
            sc.Orbit.TargetCenter = at;
            sc.Orbit.TargetSize = size;
            sc.Orbit.TargetPitch = 30f * Mathf.Deg2Rad;
        }

        private int Decided() => LaunchDay.Moments.Count(m => LaunchDay.Pick(_sim.State, m).Count > 0);

        private void Go(Menu080 sc, Step step)
        {
            Now = step;
            _time = 0f;
            _beat = _spoken = 0;
            if (step == Step.Wave || step == Step.After) { _fromUsers = _toUsers; _fromLoad = _toLoad; _toUsers = Users(Decided()); _toLoad = Load(); }
            switch (step)
            {
                case Step.Count:
                    Gesture(sc, CrewAct.CrossArms, BeatSeconds * 3f);
                    break;
                case Step.Wave:
                    sc.OfficeAudioRef?.Cue("payment");
                    Gesture(sc, CrewAct.Cheer, 3f);
                    break;
                case Step.Decide:
                    _moment = LaunchDay.Next(_sim.State);
                    _fromUsers = _toUsers = Users(Decided());
                    _fromLoad = _toLoad = Load();
                    sc.OfficeAudioRef?.Cue("fault");
                    Gesture(sc, _moment == "support" ? CrewAct.Phone : CrewAct.Think, DecideSeconds);
                    Frame(sc);
                    break;
                case Step.After:
                    var points = LaunchDay.Pick(_sim.State, _moment).GetInt("points", 0);
                    if (points > 0) sc.OfficeAudioRef?.Cue("payment");
                    Gesture(sc, points > 0 ? CrewAct.Cheer : points < 0 ? CrewAct.HoldHead : CrewAct.CrossArms, AfterSeconds);
                    break;
                case Step.Result:
                    _toUsers = Users(Decided());
                    _toLoad = Load();
                    _crew.Dismiss();
                    Restore(sc);
                    break;
            }
            sc.Refresh();
        }

        private void Gesture(Menu080 sc, CrewAct act, float seconds)
        {
            FounderGesture.Play(sc.FounderMesh, act, seconds);
            _crew.Act(act, seconds);
        }

        /// <summary>The server question is asked in front of a running cabinet, the others in front of the team.</summary>
        private void Frame(Menu080 sc)
        {
            if (_moment == "server" && sc.StudioSet != null)
                foreach (var rack in sc.StudioSet.RackLenses)
                    if (rack.Value != null && sc.StudioSet.LiveRacks.TryGetValue(rack.Key, out var live) && live.GetString("mode", "off") != "off")
                    {
                        var at = rack.Value.transform.position;
                        Look(sc, new Vector3(at.x, 0.3f, at.z), 2.8f);
                        return;
                    }
            Look(sc, _crew.Centre + Vector3.up * 0.2f, _crew.TeamSize > 2 ? 3.7f : 3.2f);
        }

        private void Restore(Menu080 sc)
        {
            if (sc.StudioSet != null) sc.StudioSet.ShownLoad = -1f;
            if (_view == null || !_view.TryGetValue("center", out var raw) || raw is not Vector3 center) return;
            sc.Orbit.TargetCenter = center;
            sc.Orbit.TargetPitch = (float)_view.GetDouble("pitch", sc.Orbit.TargetPitch);
            sc.Orbit.TargetSize = (float)_view.GetDouble("size", sc.Orbit.TargetSize);
        }

        // ---------------------------------------------------------------- player actions

        public void Publish(Menu080 sc)
        {
            if (Now == Step.Ready) Go(sc, Step.Count);
        }

        /// <summary>Jumps over the show, never over a decision.</summary>
        public void Skip(Menu080 sc)
        {
            if (Now == Step.Ready || Now == Step.Count || Now == Step.Wave) Go(sc, Step.Decide);
            else if (Now == Step.After) Go(sc, LaunchDay.Next(_sim.State) == "" ? Step.Result : Step.Decide);
        }

        /// <summary>For a launch the player does not want to watch: the team answers everything the cautious way.</summary>
        public void LeaveToTeam(Menu080 sc)
        {
            if (Now != Step.Ready) return;
            for (var next = LaunchDay.Next(_sim.State); next != ""; next = LaunchDay.Next(_sim.State))
                if (!LaunchDay.Decide(_sim.State, LaunchDay.TeamChoice(_sim.State, next), true)) break;
            Go(sc, Step.Result);
        }

        public void Decide(Menu080 sc, string option, bool byTeam = false)
        {
            if (Now == Step.Decide && LaunchDay.Decide(_sim.State, option, byTeam)) Go(sc, Step.After);
        }

        public void Close(Menu080 sc)
        {
            if (Now != Step.Result) return;
            Now = Step.None;
            sc.ContinueLaunch();
            // The founder was busy when the launch came: back to the same desk.
            if (_resumeDesk != null && !sc.LaunchPending() && sc.Sim.Office.GetString("job", "") != "" && sc.Sim.Office.GetDouble("minute", 540.0) < OfficeClock.CloseFor(sc.Sim.State))
                sc.StartSceneWork(_resumeDesk);
        }

        /// <summary>Another game was opened or the office was left.</summary>
        public void Abort(Menu080 sc)
        {
            if (Now == Step.None) return;
            Now = Step.None;
            _crew.Dismiss();
            if (sc.StudioSet != null) sc.StudioSet.ShownLoad = -1f;
        }

        public void Keys(Menu080 sc)
        {
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter) && !Input.GetKeyDown(KeyCode.Space)) return;
            if (Now == Step.Ready) Publish(sc);
            else if (Now == Step.Result) Close(sc);
        }

        public void Tick(Menu080 sc, float delta)
        {
            if (sc.Paper != null && sc.Paper.Find(Panel) == null) sc.Refresh();
            if (sc.IsoCamera != null) sc.Orbit.Tick(sc.IsoCamera, delta, sc.Data());
            delta = Mathf.Min(delta, 0.1f);
            if (Now != Step.Result) _crew.Tick(delta);
            if (sc.StudioSet != null && Now != Step.Result)
            {
                sc.StudioSet.ShownLoad = ShownLoad();
                sc.StudioSet.Signals(sc.Data(), sc.Person != null ? sc.Person.transform.position : Vector3.zero, false);
            }
            _time += delta;
            switch (Now)
            {
                case Step.Count:
                    var beat = Mathf.FloorToInt(_time / BeatSeconds);
                    if (beat >= 3) { Go(sc, Step.Wave); return; }
                    if (beat != _beat || _spoken == 0) { _beat = beat; _spoken = 1; sc.OfficeAudioRef?.Cue("place"); }
                    break;
                case Step.Wave:
                    if (_time >= WaveSeconds) { Go(sc, Step.Decide); return; }
                    var said = Mathf.Clamp(Mathf.FloorToInt((_time - 0.5f) / 1.1f) + 1, 0, 3);
                    if (said != _spoken) { _spoken = said; sc.Refresh(); }
                    break;
                case Step.Decide:
                    if (_time >= DecideSeconds) { Decide(sc, LaunchDay.TeamChoice(_sim.State, _moment), true); return; }
                    break;
                case Step.After:
                    if (_time >= AfterSeconds) { Skip(sc); return; }
                    break;
            }
            Live();
        }

        // ---------------------------------------------------------------- numbers on show

        /// <summary>Shown only: good preparation and good decisions bring more people. Money and capacity count businesses.</summary>
        private float Users(int decided)
        {
            var share = 0.4f;
            for (var i = 0; i < decided; i++)
            {
                var points = LaunchDay.Pick(_sim.State, LaunchDay.Moments[i]).GetInt("points", 0);
                share += points > 0 ? 0.2f : points == 0 ? 0.12f : 0.04f;
            }
            return Mathf.Round((Now == Step.Ready || Now == Step.Count || Now == Step.None && decided == 0 ? 0f : 1f) * share * (200f + 8f * LaunchDay.Base(_sim.State)));
        }

        private float Load()
        {
            var ready = LaunchDay.Ready(_sim.State, "server");
            return LaunchDay.Pick(_sim.State, "server").GetString("option", "") switch
            {
                "rent" => 0.58f,
                "queue" => 0.78f,
                "hold" => ready ? 0.84f : 1f,
                _ => ready ? 0.76f : 0.97f,
            };
        }

        private float Progress() => Now == Step.Wave ? Mathf.SmoothStep(0f, 1f, _time / (WaveSeconds - 0.8f)) : Now == Step.After ? Mathf.SmoothStep(0f, 1f, _time / 2.2f) : 1f;
        private float ShownLoad() => Now == Step.Ready || Now == Step.Count ? 0.1f : Mathf.Lerp(_fromLoad, _toLoad, Progress());

        private void Live()
        {
            if (_big != null)
            {
                _big.text = (3 - Mathf.Clamp(_beat, 0, 2)).ToString();
                _big.rectTransform.localScale = Vector3.one * (1.25f - 0.35f * Mathf.Clamp01(_time / BeatSeconds - _beat));
            }
            if (_users != null) _users.text = Mathf.RoundToInt(Mathf.Lerp(_fromUsers, _toUsers, Progress())).ToString();
            var load = ShownLoad();
            if (_load != null) _load.text = DisplayText.Locale == "tr" ? $"%{Mathf.RoundToInt(load * 100f)}" : $"{Mathf.RoundToInt(load * 100f)}%";
            if (_loadFill != null)
            {
                _loadFill.sizeDelta = new Vector2(220f * load, 10f);
                _loadFill.GetComponent<Image>().color = load >= 0.99f ? MenuStyle071.Danger : load > 0.8f ? MenuStyle071.Hex("#D08A1E") : MenuStyle071.Hex("#227A46");
            }
            if (_clockFill != null) _clockFill.sizeDelta = new Vector2(812f * Mathf.Clamp01(1f - _time / DecideSeconds), 6f);
            if (_clock != null) _clock.text = Mathf.CeilToInt(Mathf.Max(0f, DecideSeconds - _time)).ToString();
        }

        // ---------------------------------------------------------------- words

        private static string MomentName(Menu080 sc, string moment) => moment switch
        {
            "server" => sc.Tx("Sunucular", "Servers"),
            "bugs" => sc.Tx("Hatalar", "Bugs"),
            _ => sc.Tx("Destek", "Support"),
        };

        private string Preparation(Menu080 sc, string moment, string product)
        {
            var s = _sim.State;
            if (moment == "server")
            {
                var heat = LaunchDay.Temperature(s).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                return string.Format(sc.Tx("{0} müşterilik boş yer, oda {1} °C", "Free room for {0} customers, server room at {1} °C"), LaunchDay.FreeSlots(s), heat);
            }
            if (moment == "bugs")
            {
                var bugs = LaunchDay.OpenBugs(s, product);
                return !LaunchDay.HasDeveloper(s) ? sc.Tx("Ekipte hatayı düzeltecek yazılımcı yok", "No developer on the team to fix bugs")
                    : bugs > 0 ? string.Format(sc.Tx("Son sürümden {0} açık hata kaldı", "{0} known bugs left from the last version"), bugs)
                    : sc.Tx("Yazılımcın var, bilinen açık hata yok", "You have a developer and no known bugs");
            }
            return string.Format(sc.Tx("Sırada bekleyen destek talebi: {0}", "Support requests waiting: {0}"), s.GetInt("queue", 0));
        }

        private static (string title, string text) Question(Menu080 sc, string moment, bool ready) => moment switch
        {
            "server" => (sc.Tx("Herkes aynı anda giriyor!", "Everyone is signing in at once!"), ready
                ? sc.Tx("Hazırlığın iyi: boş yerin var ve oda serin. Böyle dayanabilir.", "You are well prepared: there is room and it is cool. It can hold like this.")
                : sc.Tx("Yer az ya da oda sıcak. Böyle bırakırsan site çökebilir.", "Little room, or too warm. Left like this, the site may go down.")),
            "bugs" => (sc.Tx("Bir müşteri hata bildirdi!", "A customer reported a bug!"), ready
                ? sc.Tx("Hazırlığın iyi: yazılımcın sorunu buldu, hemen düzeltebilir.", "You are well prepared: your developer found it and can fix it now.")
                : sc.Tx("Hazırlık eksik: aceleyle düzeltmek yeni hata çıkarabilir.", "Preparation is thin: a rushed fix may cause new bugs.")),
            _ => (sc.Tx("Telefonlar susmuyor!", "The phones will not stop ringing!"), ready
                ? sc.Tx("Hazırlığın iyi: bekleyen iş az, tek başına bile yetişirsin.", "You are well prepared: little is waiting, you can handle it alone.")
                : sc.Tx("Zaten bekleyen çok iş var. Tek başına yetişmen zor.", "Plenty is waiting already. Hard to handle alone.")),
        };

        private static string OptionName(Menu080 sc, string option) => option switch
        {
            "rent" => sc.Tx("Ek yer kirala", "Rent extra room"),
            "queue" => sc.Tx("Sırayla al", "Let them in one by one"),
            "hold" => sc.Tx("Böyle dayan", "Hold as it is"),
            "fix" => sc.Tx("Hemen düzelt", "Fix it now"),
            "rollback" => sc.Tx("Önceki sürüme dön", "Roll back"),
            "announce" => sc.Tx("Açıkça duyur", "Tell everyone openly"),
            "team" => sc.Tx("Tüm ekip desteğe", "Whole team on support"),
            "founder" => sc.Tx("Telefona ben bakarım", "I will take the calls"),
            _ => sc.Tx("Otomatik yanıt ver", "Send automatic replies"),
        };

        private string OptionHint(Menu080 sc, string option)
        {
            switch (LaunchDay.Blocked(_sim.State, option))
            {
                case "cash": return sc.Tx("Kasada yeterli para yok", "Not enough cash");
                case "backup": return sc.Tx("Yedeğin olmadığı için kapalı", "Needs a backup");
                case "team": return sc.Tx("Henüz çalışanın yok", "You have no employees yet");
            }
            return option switch
            {
                "rent" => sc.Tx("−$120  ·  güvenli", "−$120  ·  safe"),
                "queue" => sc.Tx("Ücretsiz  ·  1 talep bekler", "Free  ·  1 request waits"),
                "team" => sc.Tx("−$60 yemek  ·  güvenli", "−$60 for food  ·  safe"),
                "rollback" => sc.Tx("Ücretsiz  ·  ne kazanç ne kayıp", "Free  ·  no gain, no loss"),
                "announce" => sc.Tx("Dürüst  ·  1 talep bekler", "Honest  ·  1 request waits"),
                "auto" => sc.Tx("Ücretsiz  ·  1 talep bekler", "Free  ·  1 request waits"),
                _ => sc.Tx("Ücretsiz  ·  hazırlığına bağlı", "Free  ·  depends on preparation"),
            };
        }

        private static string Outcome(Menu080 sc, string option, bool ready) => option switch
        {
            "rent" => sc.Tx("Ek yer açıldı, herkes rahatça girdi.", "Extra room opened and everyone got in."),
            "queue" => sc.Tx("Site ayakta kaldı, bazıları biraz bekledi.", "The site stayed up; some people waited a little."),
            "hold" => ready ? sc.Tx("Sunucular dayandı, kimse beklemedi.", "The servers held and nobody waited.") : sc.Tx("Site bir süre kapandı, müşteriler içeri giremedi.", "The site went down for a while."),
            "fix" => ready ? sc.Tx("Hata dakikalar içinde düzeldi.", "The bug was fixed within minutes.") : sc.Tx("Aceleyle yapılan düzeltme yeni hata çıkardı.", "The rushed fix caused another bug."),
            "rollback" => sc.Tx("Önceki sürüme dönüldü, hata yayılmadı.", "You rolled back and the bug did not spread."),
            "announce" => sc.Tx("Hatayı saklamadın, müşteriler anlayış gösterdi.", "You did not hide it and customers understood."),
            "team" => sc.Tx("Herkes telefona geçti, kimse cevapsız kalmadı.", "Everyone took calls and nobody was left waiting."),
            "founder" => ready ? sc.Tx("Kurucuyla konuşan müşteriler çok memnun.", "Customers loved talking to the founder.") : sc.Tx("Tek başına yetişemedin, bazıları kapattı.", "Too many for one person; some hung up."),
            _ => sc.Tx("Otomatik yanıt gitti, bazıları hâlâ bekliyor.", "Automatic replies went out; some still wait."),
        };

        private static string[] Voices(Menu080 sc, string product) => product switch
        {
            "booking" => GarageLaunch.Voices(sc, (ProductIdentity.Read(sc.Sim.State) ?? new Dictionary<string, object>()).GetString("theme", "")),
            "logpulse" => new[] { sc.Tx("“Sorunu ilk kez müşteriden önce gördüm.”", "“I saw the problem before my customer did.”"), sc.Tx("“Raporlar sonunda anlaşılıyor.”", "“Reports finally make sense.”"), sc.Tx("“Ekibe hemen açtım.”", "“I opened it to my team right away.”") },
            "payshield" => new[] { sc.Tx("“İlk ödeme saniyeler içinde geldi!”", "“The first payment arrived in seconds!”"), sc.Tx("“Kart derdi bitti.”", "“No more card trouble.”"), sc.Tx("“Muhasebecim bile sevdi.”", "“Even my accountant likes it.”") },
            _ => new[] { sc.Tx("“Dosyalarım artık güvende.”", "“My files are safe now.”"), sc.Tx("“Eski diski çekmeceye kaldırdım.”", "“The old drive went in a drawer.”"), sc.Tx("“Yükleme çok hızlı.”", "“Uploads are really fast.”") },
        };

        private static string Headline(Menu080 sc, int score, bool stumbled) =>
            score >= 80 && stumbled ? sc.Tx("Zor anlar yaşandı ama ekip toparladı", "There were hard moments, but the team recovered") :
            score >= 90 ? sc.Tx("Şehir bu lansmanı konuşuyor", "The whole city is talking about it")
            : score >= 80 ? sc.Tx("Güçlü bir lansman: yeni müşteriler yolda", "A strong launch: new customers are coming")
            : score >= 60 ? sc.Tx("Sorunsuz sayılır, ama akılda kalmadı", "Went fine, but few will remember it")
            : sc.Tx("Zor bir gündü, toparlanma zamanı", "A hard day; time to recover");

        // ---------------------------------------------------------------- drawing

        private static void Mark(Menu080 sc, Transform parent, string product, string name, float x, float y, float size)
        {
            if (product == "booking" && ProductSetup.Logo(sc, parent, x, y, size)) return;
            var tile = MenuStyle071.Surface(parent, x, y, size, size, MenuStyle071.Accent);
            tile.name = "ProductLogo";
            var letter = sc.Put(name.Length > 0 ? name.Substring(0, 1) : "", 0, 0, Mathf.RoundToInt(size), Mathf.RoundToInt(size), Mathf.RoundToInt(size * 0.5f), Color.white, tile);
            letter.alignment = TextAlignmentOptions.Center;
        }

        public void Draw(Menu080 sc)
        {
            if (sc.Paper == null) return;
            _big = _users = _load = _clock = null;
            _loadFill = _clockFill = null;
            foreach (Transform other in sc.Paper) other.gameObject.SetActive(false);
            var guard = UiHelpers.CreatePanel(Panel, sc.Paper, MenuStyle071.Hex("#1F243000"));
            MenuStyle071.Place(guard, 0, 0, 1280, 720);
            var report = ProductPortfolio.Pending(sc.Sim.State);
            var product = report.GetString("product", "");
            var name = ProductPortfolioPanel.NameOf(sc, product);
            var full = name + " " + report.GetString("version", "");
            if (Now == Step.Result) { Report(sc, guard, report, name); return; }

            var tall = Now == Step.Ready ? 262 : Now == Step.Decide ? 210 : 184;
            var bar = MenuStyle071.Surface(guard, 210, 698 - tall, 860, tall);
            bar.name = "BigLaunchBar";
            TextMeshProUGUI Line(string id, string text, float x, float y, float w, float h, int size, Color color, Transform parent = null)
                => sc.ManagementMenu.BoardLine(sc, parent ?? bar, id, text, x, y, w, h, size, color);
            void Heading(string title, string text, Color color, float width = 740)
            {
                Mark(sc, bar, product, name, 24, 20, 56);
                Line("LaunchTitle", title, 96, 16, width, 38, 27, color);
                Line("LaunchText", text, 96, 56, 740, 28, 17, MenuStyle071.Muted);
            }

            switch (Now)
            {
                case Step.Ready:
                    Heading(string.Format(sc.Tx("{0} yayına hazır", "{0} is ready to launch"), full),
                        _crew.TeamSize > 0 ? sc.Tx("Ekip toplandı. Hazırlığın ne kadar iyiyse kararların o kadar tutar.", "The team is here. The better you prepared, the better your decisions work out.")
                            : sc.Tx("Hazırlığın ne kadar iyiyse kararların o kadar tutar.", "The better you prepared, the better your decisions work out."), MenuStyle071.Ink);
                    for (var i = 0; i < LaunchDay.Moments.Length; i++)
                    {
                        var moment = LaunchDay.Moments[i];
                        var ready = LaunchDay.Ready(_sim.State, moment);
                        var y = 98 + i * 30;
                        Line("LaunchCheck" + i, MomentName(sc, moment), 24, y, 120, 26, 17, MenuStyle071.Ink);
                        Line("LaunchCheckText" + i, Preparation(sc, moment, product), 150, y, 560, 26, 16, MenuStyle071.Muted);
                        Line("LaunchCheckState" + i, ready ? sc.Tx("Hazır", "Ready") : sc.Tx("Eksik", "Weak"), 726, y, 110, 26, 17, ready ? MenuStyle071.Lime : MenuStyle071.Gold).alignment = TextAlignmentOptions.TopRight;
                    }
                    sc.Btn("LaunchTeam", sc.Tx("Ekibe bırak", "Leave it to the team"), () => LeaveToTeam(sc), 24, 194, 210, 50, false, bar);
                    sc.Btn("LaunchSkip", sc.Tx("Kararlara geç", "Go to the decisions"), () => Skip(sc), 246, 194, 210, 50, false, bar);
                    sc.Btn("LaunchPublish", sc.Tx("Yayınla", "Publish"), () => Publish(sc), 540, 194, 296, 50, true, bar);
                    break;
                case Step.Count:
                    var disc = MenuStyle071.Surface(guard, 900, 110, 180, 180, MenuStyle071.Accent);
                    disc.name = "LaunchCount";
                    _big = sc.Put("3", 0, 0, 180, 180, 118, Color.white, disc);
                    _big.alignment = TextAlignmentOptions.Center;
                    _big.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    _big.rectTransform.anchoredPosition = new Vector2(90f, -90f);
                    Heading(string.Format(sc.Tx("{0} yayına çıkıyor…", "{0} is going live…"), full), sc.Tx("Herkes nefesini tuttu.", "Everyone is holding their breath."), MenuStyle071.Ink);
                    sc.Btn("LaunchSkip", sc.Tx("Hızlı geç", "Skip the show"), () => Skip(sc), 666, 116, 170, 50, false, bar);
                    break;
                case Step.Wave:
                    Heading(string.Format(sc.Tx("{0} yayında!", "{0} is live!"), full), sc.Tx("Kullanıcılar akın ediyor, sunucular ısınıyor.", "Users are pouring in and the servers are warming up."), MenuStyle071.Lime);
                    Meters(sc, bar);
                    sc.Btn("LaunchSkip", sc.Tx("Hızlı geç", "Skip the show"), () => Skip(sc), 666, 116, 170, 50, false, bar);
                    var voices = Voices(sc, product);
                    for (var i = 0; i < Mathf.Min(_spoken, voices.Length); i++)
                    {
                        var bubble = MenuStyle071.Surface(guard, i == 1 ? 40 : 890, 70 + i * 110, 360, 58);
                        bubble.name = "LaunchVoice" + i;
                        Line("LaunchVoiceText" + i, voices[i], 16, 17, 328, 30, 18, MenuStyle071.Ink, bubble);
                    }
                    break;
                case Step.Decide:
                    var (title, text) = Question(sc, _moment, LaunchDay.Ready(_sim.State, _moment));
                    Heading($"{Decided() + 1}/3   {title}", text, MenuStyle071.Ink, 670);
                    _clock = Line("LaunchClock", "", 790, 16, 46, 38, 26, MenuStyle071.Gold);
                    _clock.alignment = TextAlignmentOptions.TopRight;
                    var track = UiHelpers.CreatePanel("LaunchClockTrack", bar, MenuStyle071.Track);
                    MenuStyle071.Place(track, 24, 93, 812, 6);
                    _clockFill = UiHelpers.CreatePanel("LaunchClockFill", track, MenuStyle071.Fill);
                    MenuStyle071.Place(_clockFill, 0, 0, 812, 6);
                    var options = LaunchDay.Options(_moment);
                    for (var i = 0; i < options.Count; i++)
                    {
                        var option = options[i];
                        var x = 24 + i * 274;
                        var pick = sc.Btn("Launch_" + option, OptionName(sc, option), () => Decide(sc, option), x, 114, 264, 48, false, bar);
                        pick.interactable = LaunchDay.Blocked(_sim.State, option) == "";
                        Line("LaunchHint" + i, OptionHint(sc, option), x, 168, 264, 26, 15, MenuStyle071.Muted).alignment = TextAlignmentOptions.Center;
                    }
                    break;
                case Step.After:
                    var done = LaunchDay.Pick(_sim.State, _moment);
                    var points = done.GetInt("points", 0);
                    Heading(Outcome(sc, done.GetString("option", ""), LaunchDay.Ready(_sim.State, _moment)),
                        (done.GetBool("team", false) ? sc.Tx("Süre doldu, kararı ekip verdi.  ", "Time ran out, the team decided.  ") : "") + string.Format(sc.Tx("Lansman puanı {0}", "Launch score {0}"), Signed(points)),
                        points > 0 ? MenuStyle071.Lime : points < 0 ? MenuStyle071.Danger : MenuStyle071.Ink);
                    Meters(sc, bar);
                    sc.Btn("LaunchSkip", sc.Tx("Devam", "Continue"), () => Skip(sc), 666, 116, 170, 50, false, bar);
                    break;
            }
            Live();
        }

        private static string Signed(int points) => points > 0 ? "+" + points : points < 0 ? "−" + -points : "±0";

        private void Meters(Menu080 sc, Transform bar)
        {
            _users = sc.ManagementMenu.BoardLine(sc, bar, "LaunchUsers", "0", 24, 102, 120, 46, 40, MenuStyle071.Ink);
            sc.ManagementMenu.BoardLine(sc, bar, "LaunchUsersLabel", sc.Tx("kullanıcı", "users"), 24, 148, 120, 24, 15, MenuStyle071.Muted);
            sc.ManagementMenu.BoardLine(sc, bar, "LaunchLoadLabel", sc.Tx("Sunucu doluluğu", "Server load"), 190, 110, 150, 24, 15, MenuStyle071.Muted);
            _load = sc.ManagementMenu.BoardLine(sc, bar, "LaunchLoad", "", 340, 110, 70, 24, 16, MenuStyle071.Ink);
            _load.alignment = TextAlignmentOptions.TopRight;
            var track = UiHelpers.CreatePanel("LaunchLoadTrack", bar, MenuStyle071.Track);
            MenuStyle071.Place(track, 190, 142, 220, 10);
            _loadFill = UiHelpers.CreatePanel("LaunchLoadFill", track, MenuStyle071.Fill);
            MenuStyle071.Place(_loadFill, 0, 0, 0, 10);
        }

        private void Report(Menu080 sc, RectTransform guard, Dictionary<string, object> report, string name)
        {
            guard.GetComponent<Image>().color = MenuStyle071.Hex("#1F243040");
            var card = MenuStyle071.Surface(guard, 250, 54, 780, 612);
            card.name = "BigLaunchReport";
            TextMeshProUGUI Line(string id, string text, float x, float y, float w, float h, int size, Color color, Transform parent = null)
                => sc.ManagementMenu.BoardLine(sc, parent ?? card, id, text, x, y, w, h, size, color);
            var s = _sim.State;
            var score = report.GetInt("score", 0);
            var bonus = report.GetBool("bonus", false);

            Mark(sc, card, report.GetString("product", ""), name, 28, 26, 64);
            Line("LaunchKicker", string.Format(sc.Tx("LANSMAN GÜNÜ   ·   {0}  {1}   ·   {2}. gün", "LAUNCH DAY   ·   {0}  {1}   ·   Day {2}"), name, report.GetString("version", ""), report.GetInt("day", 1)), 110, 24, 640, 26, 15, MenuStyle071.Accent);
            Line("LaunchHeadline", Headline(sc, score, LaunchDay.Moments.Any(m => LaunchDay.Pick(s, m).GetInt("points", 0) < 0)), 110, 50, 640, 44, 28, MenuStyle071.Ink);

            var sum = LaunchDay.Points(s);
            var facts = new[]
            {
                (LaunchDay.Base(s).ToString(), sc.Tx("hazırlık puanı", "preparation"), MenuStyle071.Ink),
                (Signed(sum), sc.Tx("kararların", "your decisions"), sum < 0 ? MenuStyle071.Danger : MenuStyle071.Lime),
                (score + " / 100", sc.Tx("lansman puanı", "launch score"), MenuStyle071.Accent),
                (Mathf.RoundToInt(_toUsers).ToString(), sc.Tx("ilk gün kullanıcı", "users on day one"), MenuStyle071.Ink),
            };
            for (var i = 0; i < facts.Length; i++)
            {
                var tile = MenuStyle071.Surface(card, 28 + i * 183, 112, 175, 82, MenuStyle071.WorkInset);
                Line("LaunchFact" + i, facts[i].Item1, 12, 8, 151, 40, 27, facts[i].Item3, tile);
                Line("LaunchFactLabel" + i, facts[i].Item2, 12, 49, 151, 25, 15, MenuStyle071.Muted, tile);
            }

            Line("LaunchChoices", sc.Tx("Puanın nereden geldi?", "Where the score came from"), 28, 208, 724, 30, 19, MenuStyle071.Ink);
            for (var i = 0; i < LaunchDay.Moments.Length; i++)
            {
                var moment = LaunchDay.Moments[i];
                var pick = LaunchDay.Pick(s, moment);
                var points = pick.GetInt("points", 0);
                var y = 242 + i * 32;
                Line("LaunchPick" + i, MomentName(sc, moment), 28, y, 110, 28, 16, MenuStyle071.Ink);
                Line("LaunchPickText" + i, Outcome(sc, pick.GetString("option", ""), LaunchDay.Ready(s, moment)) + (pick.GetBool("team", false) ? sc.Tx("  (ekip kararı)", "  (team's choice)") : ""), 142, y, 540, 28, 16, MenuStyle071.Muted);
                Line("LaunchPickPoints" + i, Signed(points), 690, y, 62, 28, 17, points > 0 ? MenuStyle071.Lime : points < 0 ? MenuStyle071.Danger : MenuStyle071.Muted).alignment = TextAlignmentOptions.TopRight;
            }

            Line("LaunchVoicesTitle", sc.Tx("Müşteriler ne diyor?", "What customers say"), 28, 350, 724, 30, 19, MenuStyle071.Ink);
            var comments = report.GetList("comments");
            for (var i = 0; i < Mathf.Min(3, comments.Count); i++)
                if (comments[i] is Dictionary<string, object> said)
                    Line("LaunchComment" + i, sc.Tx(said.GetString("tr", ""), said.GetString("en", "")), 28, 384 + i * 31, 724, 28, 16, MenuStyle071.Muted);

            var weak = LaunchDay.Moments.FirstOrDefault(m => !LaunchDay.Ready(s, m));
            Line("LaunchBonus", bonus ? sc.Tx("80 puanı geçtin: güven arttı, sonraki iş günü bir müşteri kendiliğinden başvuracak.", "Above 80: trust went up and one customer will apply on the next working day.")
                : score < Comeback.Low ? string.Format(sc.Tx("Toparlanma hedefi açıldı: {0} iş günü içinde en az {1} puanlık bir sürüm çıkar, güven geri gelsin.", "Comeback goal: release a version worth {1} points within {0} working days and trust returns."), Comeback.Days, Comeback.Target)
                : weak == null ? sc.Tx("80 puanın altında kaldı: bu kez ek başvuru yok. Güven arttıkça hazırlık puanın da artar.", "Below 80: no extra lead this time. Preparation grows with trust.")
                : string.Format(sc.Tx("80 puanın altında kaldı: bu kez ek başvuru yok. Sonraki sürümden önce şunu güçlendir: {0}.", "Below 80: no extra lead this time. Before the next version, strengthen: {0}."), MomentName(sc, weak)),
                28, 488, 724, 30, 16, bonus ? MenuStyle071.Lime : MenuStyle071.Gold);
            sc.Btn("LaunchDone", sc.Tx("Ofise dön", "Back to the office"), () => Close(sc), 492, 538, 260, 52, true, card);
        }
    }
}
