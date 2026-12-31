using System;
using System.Collections;
using System.Collections.Generic;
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
    /// Base menu shell layer (0.7.1) hosting title, pause, settings, company desk,
    /// HUD, confirmation dialogs, and 1280x720 scaled canvas layout.
    /// </summary>
    public class Menu071 : Main
    {
        public string Stage = "title";
        public int Area = 0;
        public string StageBack = "title";
        public string ConfirmAction = "";
        public RectTransform View;
        public RectTransform Paper;
        public Camera StageCam;
        public bool PlayingSession = false;
        public int Generation = 0;
        public string Note = "";
        public string QaTag = "";
        public string FocusId = "";
        public int ScrollPos = 0;

        public int EquipmentGroup = 0;
        public int EquipmentIndex = 0;
        public ScrollRect MyScroll;
        public RectTransform PreviewBox;

        public string Tx(string tr, string en) => Locale == "tr" ? tr : en;

        public override void SetActiveCamera(Camera target)
        {
            base.SetActiveCamera(target);
            if (StageCam != null) StageCam.enabled = StageCam == target;
        }

        public override void OnReady()
        {
            foreach (var arg in DeveloperArgs())
            {
                if (arg.StartsWith("--menu-qa="))
                    QaTag = arg.Substring("--menu-qa=".Length);
            }
            base.OnReady();

            var camGo = new GameObject("StageCamera");
            camGo.transform.SetParent(transform, false);
            StageCam = camGo.AddComponent<Camera>();
            StageCam.orthographic = true;
            StageCam.orthographicSize = 3.05f;
            StageCam.backgroundColor = MenuStyle071.Hex("#b7cbca");
            StageCam.clearFlags = CameraClearFlags.SolidColor;
            var target = new Vector3(-1.35f, 0.72f, -1.15f);
            StageCam.transform.position = target + new Vector3(6.2f, 4.9f, 7.6f);
            StageCam.transform.LookAt(target);
            SetActiveCamera(StageCam);
            TitlePose(true);

            var mainCanvas = transform.Find("MainCanvas");
            if (mainCanvas != null) mainCanvas.gameObject.SetActive(false);

            var canvasGo = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            View = new GameObject("MenuView", typeof(RectTransform)).GetComponent<RectTransform>();
            View.SetParent(canvasGo.transform, false);
            View.anchorMin = Vector2.zero;
            View.anchorMax = Vector2.one;
            View.offsetMin = Vector2.zero;
            View.offsetMax = Vector2.zero;

            Paper = new GameObject("Paper", typeof(RectTransform)).GetComponent<RectTransform>();
            Paper.SetParent(View, false);
            Paper.sizeDelta = new Vector2(1280f, 720f);
            ScaleUi();

            if (!string.IsNullOrEmpty(QaTag))
                ChangeLocale(QaTag.StartsWith("en") ? "en" : "tr");
            Refresh();
        }

        public void ScaleUi()
        {
            if (Paper == null || View == null) return;
            Paper.anchorMin = new Vector2(0.5f, 0.5f);
            Paper.anchorMax = new Vector2(0.5f, 0.5f);
            Paper.pivot = new Vector2(0.5f, 0.5f);
            Paper.sizeDelta = new Vector2(1280f, 720f);
            Paper.localScale = Vector3.one;
            Paper.anchoredPosition = Vector2.zero;
        }

        public bool ValidSave()
        {
            return ChapterSave.ReadSlot(ChapterSave.DefaultPath, 0).Count > 0
                || ChapterSave.ReadSlot(ChapterSave.DefaultPath, 1).Count > 0;
        }

        public override void Refresh()
        {
            base.Refresh();
            if (Paper != null) Render();
        }

        public virtual void Nav(string s)
        {
            Note = "";
            Stage = s;
            ConfirmAction = "";
            FocusId = "";
            ScrollPos = 0;
            Time.timeScale = (s == "pause" || ((s == "settings" || s == "slots") && StageBack == "pause")) ? 0f : 1f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            if (s == "title" || ((s == "settings" || s == "slots") && StageBack == "title"))
            {
                SetActiveCamera(StageCam);
                TitlePose(true);
            }
            else if (Walk)
            {
                SetActiveCamera(PovCamera);
            }
            else
            {
                SetActiveCamera(IsoCamera);
            }
            Refresh();
        }

        public void GoTab(int t)
        {
            int[] map = { 0, 3, 2 };
            Section(map[Mathf.Clamp(t, 0, 2)]);
        }

        public void Section(int i)
        {
            Area = i;
            ActiveTab = i == 2 ? 2 : 0;
            Nav("company");
        }

        public virtual void NewShift()
        {
            Generation += 1;
            Working = false;
            PlayingSession = true;
            TitlePose(false);
            Walk = false;
            if (Person != null) Person.SetActive(true);
            ResetDay();
            SaveInfo = "";
            Section(0);
        }

        public virtual void ResumeSlot()
        {
            if (!SaveSlots.LoadSlot(Sim.State, 0))
            {
                Note = Tx("Kayıt okunamadı.", "The save could not be read.");
                Refresh();
                return;
            }
            Generation += 1;
            Working = false;
            PlayingSession = true;
            TitlePose(false);
            Evening = Sim.Phase == 7;
            SyncGearScene();
            SyncAnnex();
            Section(0);
        }

        public void GoSettings()
        {
            StageBack = Stage;
            Nav("settings");
        }

        public void SaveGame()
        {
            var yes = ChapterSave.SaveFrom(Sim.State);
            Note = yes
                ? Tx("Vardiya kaydedildi.", "Shift saved.")
                : Tx("Kaydedilemedi. Önceki kayıt korundu.", "Save failed. Previous save preserved.");
            Refresh();
        }

        public void ConfirmAsk(string a)
        {
            ConfirmAction = a;
            Refresh();
        }

        public virtual void ConfirmYes()
        {
            var act = ConfirmAction;
            ConfirmAction = "";
            switch (act)
            {
                case "quit":
                    Application.Quit();
                    break;
                case "new":
                    NewShift();
                    break;
                case "title":
                    Generation += 1;
                    Working = false;
                    PlayingSession = false;
                    Nav("title");
                    break;
                default:
                    Refresh();
                    break;
            }
        }

        public virtual void OnInput()
        {
            if (Paper == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (!string.IsNullOrEmpty(ConfirmAction)) ConfirmAsk("");
                else if (Stage == "settings") Nav(StageBack);
                else if (Stage == "pause") Nav("play");
                else if (Stage == "company") Nav("play");
                else if (Stage == "play") Nav("pause");
            }
            else if (Input.GetKeyDown(KeyCode.M)
                && (Stage == "play" || Stage == "company")
                && !Input.GetKey(KeyCode.LeftControl)
                && !Input.GetKey(KeyCode.RightControl))
            {
                if (Stage == "play") Section(Area);
                else Nav("play");
            }
        }

        public override void OnUnhandledKeyInput()
        {
            if (Stage != "play") return;
            if (Input.GetKeyDown(KeyCode.Escape) && Screen.fullScreen)
            {
                SetDisplayChoice(1);
                return;
            }
            if (!Working)
            {
                if (Input.GetKeyDown(KeyCode.F5))
                {
                    SaveInfo = ChapterSave.SaveFrom(Sim.State) ? "Vardiya kaydedildi." : DisplayText.L("Kayıt yazılamadı; önceki kayıt korundu.");
                    Refresh();
                }
                else if (Input.GetKeyDown(KeyCode.F9))
                {
                    LoadChapter();
                }
            }
        }

        public override void OnTick(float delta)
        {
            if (Stage == "play") base.OnTick(delta);
        }

        public void RunWork()
        {
            if (Working) return;
            StartCoroutine(RunWorkRoutine(Generation));
        }

        private IEnumerator RunWorkRoutine(int token)
        {
            Working = true;
            Refresh();
            while (Sim.Phase == 1 && token == Generation)
            {
                yield return new WaitForSeconds(0.62f);
                if (token != Generation) yield break;
                Sim.Work();
                Refresh();
            }
            Working = false;
            Refresh();
        }

        public static string NamePart(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Element";
            return id.Replace("/", "_").Replace(":", "_").Replace(" ", "_");
        }

        public TextMeshProUGUI Put(string t, int x, int y, int w, int h, int px = 16, Color? c = null, Transform p = null)
        {
            var label = UiHelpers.CreateLabel("Label", p ?? Paper, t, px);
            label.color = c ?? MenuStyle071.Ink;
            MenuStyle071.Place(label.rectTransform, x, y, w, h);
            return label;
        }

        public virtual Button Btn(string id, string t, Action cb, int x, int y, int w, int h = 42, bool hot = false, Transform p = null)
        {
            var button = UiHelpers.CreateButton(NamePart(id), p ?? Paper, t, cb);
            MenuStyle071.Paint(button, hot);
            MenuStyle071.Place(button.GetComponent<RectTransform>(), x, y, w, h);
            return button;
        }

        public void Mark(int x, int y)
        {
            Color[] colors = { MenuStyle071.Lime, MenuStyle071.Muted, MenuStyle071.Gold };
            for (var i = 0; i < 3; i++)
            {
                var rt = UiHelpers.CreatePanel($"Mark{i}", Paper, colors[i]);
                rt.GetComponent<Image>().raycastTarget = false;
                MenuStyle071.Place(rt, x + 9 * i, y + 12 - i * 6, 5, 8 + i * 6);
            }
        }

        public virtual void Render()
        {
            if (Paper == null) return;
            NodeHelpers.ClearChildren(Paper);
            switch (Stage)
            {
                case "title": TitlePage(); break;
                case "pause": PausePage(); break;
                case "company": CompanyPage(); break;
                case "settings": SettingsPage(); break;
                case "play": Hud(); break;
            }
            if (!string.IsNullOrEmpty(ConfirmAction)) Confirmation();
            else if (!string.IsNullOrEmpty(Note)) Put(Note, 68, 645, 560, 32, 16, MenuStyle071.Lime);
        }

        public void TitlePose(bool seated)
        {
            if (FounderAnimator == null || Person == null) return;
            Person.SetActive(true);
            Person.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
            Person.transform.localPosition = new Vector3(-1.55f, 0f, seated ? -0.49f : 0.3f);
            if (OfficeChair != null)
                OfficeChair.transform.localPosition = new Vector3(-1.55f, 0f, seated ? -0.33f : 0.47f);
            FounderAnimator.Play(seated ? "Work" : "Idle");
        }

        public virtual void TitlePage()
        {
            MenuStyle071.Fade(Paper, 1f, 0.035f);
            Mark(72, 61);
            Put("SAASGAME    /    " + Tx("KURUCU SERİSİ", "FOUNDER SERIES"), 108, 52, 440, 40, 15, MenuStyle071.Muted);
            Put(Tx("İLK VARDİYA", "FIRST SHIFT"), 68, 137, 575, 84, 64);
            Put(Tx("Bir masa. Bir müşteri. Kendi bulut şirketin.", "One desk. One client. Your own cloud company."), 72, 225, 575, 40, 21, MenuStyle071.Muted);
            var saved = ValidSave();
            var a = Btn("Continue", Tx("Vardiyaya devam et", "Continue shift"), ResumeSlot, 72, 305, 344, 51, saved);
            a.interactable = saved;
            Btn("New", Tx("Yeni şirket kur", "Start a company"), () =>
            {
                if (ValidSave()) ConfirmAsk("new");
                else NewShift();
            }, 72, 367, 344, 50, !saved);
            Btn("Settings", Tx("Ayarlar", "Settings"), GoSettings, 72, 430, 164);
            Btn("Quit", Tx("Çıkış", "Quit"), () => ConfirmAsk("quit"), 247, 430, 169);
            Put(saved ? Tx("Kayıt bulundu", "Saved shift available") : Tx("Bu profilde henüz kayıt yok.", "No saved shift in this profile yet."), 73, 490, 410, 27, 15, MenuStyle071.Muted);
            Put("01   /   " + Tx("KURUCU OFİSİ", "FOUNDER OFFICE"), 72, 642, 440, 28, 15, MenuStyle071.Gold);
            Put(Tx("YEREL", "LOCAL") + "   /   0.15.0", 1057, 642, 180, 28, 15, MenuStyle071.Ink);
        }

        public virtual void Hud()
        {
            var bar = MenuStyle071.Surface(Paper, 28, 26, 302, 76, new Color(0.08f, 0.16f, 0.19f, 0.93f));
            Put($"{Tx("VARDİYA", "SHIFT")}   /   {Sim.Day:D2}", 16, 6, 177, 27, 14, MenuStyle071.Muted, bar);
            Put($"${Sim.Cash}", 16, 31, 184, 34, 25, MenuStyle071.Ink, bar);
            Btn("Company", Tx("Şirket  [M]", "Company  [M]"), () => Section(Area), 965, 28, 158, 44, true);
            Btn("Pause", Tx("Mola  [Esc]", "Pause  [Esc]"), () => Nav("pause"), 1130, 28, 122, 44);
            Put(Walk ? Tx("WASD   Yürü     V   Kamera", "WASD   Walk     V   Camera") : Tx("V   Kamera", "V   Camera"), 30, 658, 460, 37, 16, MenuStyle071.Ink);
        }

        public virtual void PausePage()
        {
            MenuStyle071.Fade(Paper, 0.97f, 0.40f);
            Mark(68, 75);
            Put("SAASGAME   /   " + Tx("OTURUM", "SESSION"), 105, 67, 440, 36, 15, MenuStyle071.Muted);
            Put(Tx("Vardiya durdu.", "Shift paused."), 65, 159, 600, 76, 52);
            Put(Tx("Sen dönene kadar iş ilerlemez.", "Work stays put until you return."), 68, 233, 540, 34, 20, MenuStyle071.Muted);
            Btn("Resume", Tx("Oyuna dön", "Resume game"), () => Nav("play"), 68, 308, 345, 46, true);
            Btn("Save", Tx("Vardiyayı kaydet", "Save shift"), SaveGame, 68, 367, 345, 46);
            Btn("Settings", Tx("Ayarlar", "Settings"), GoSettings, 68, 425, 345, 46);
            Btn("Title", Tx("Ana menüye dön", "Return to title"), () => ConfirmAsk("title"), 68, 483, 345, 46);
            Put($"{Tx("Kasa", "Cash")}    ${Sim.Cash}", 69, 558, 390, 40, 22, MenuStyle071.Gold);
        }

        public virtual void SettingsPage()
        {
            MenuStyle071.Fade(Paper, 0.98f, 0.4f);
            Put(Tx("Ayarlar", "Settings"), 68, 110, 520, 84, 52);
            Put(Tx("DİL", "LANGUAGE"), 70, 219, 400, 32, 15, MenuStyle071.Muted);
            Btn("Locale", "Türkçe   /   English", () => { ChangeLocale(Locale == "tr" ? "en" : "tr"); Refresh(); }, 68, 259, 350);
            Put(Tx("GÖRÜNTÜ", "DISPLAY"), 70, 334, 400, 32, 15, MenuStyle071.Muted);
            var nativeLabel = $"{Tx("Yerel · Tam ekran", "Native · Fullscreen")}  {Screen.currentResolution.width} × {Screen.currentResolution.height}";
            Btn("Native", nativeLabel, () => { SetDisplayChoice(2); Refresh(); }, 68, 375, 350, 42, DisplayPrefsNativeFullscreen);
            Btn("High", "1920 × 1080", () => { SetDisplayChoice(0); Refresh(); }, 68, 425, 172, 42, DisplayPrefsDesired == 0 && !DisplayPrefsNativeFullscreen);
            Btn("Low", "1280 × 720", () => { SetDisplayChoice(1); Refresh(); }, 247, 425, 171, 42, DisplayPrefsDesired == 1);

            var soundCard = MenuStyle071.Surface(Paper, 510, 211, 466, 268, new Color(0.07f, 0.15f, 0.18f, 0.93f));
            Put(Tx("OFİS SESLERİ", "OFFICE AUDIO"), 24, 12, 410, 32, 15, MenuStyle071.Muted, soundCard);
            var soundOn = OfficeAudio.GetSoundEnabled();
            var volPct = OfficeAudio.GetVolumePercent();
            Btn("SoundToggle", soundOn ? Tx("Ses açık", "Sound on") : Tx("Ses kapalı", "Sound off"),
                () => AdjustSound(!soundOn, volPct, "SoundToggle"), 24, 56, 416, 44, soundOn, soundCard);
            Put(Tx("SES DÜZEYİ", "VOLUME"), 24, 114, 405, 26, 15, MenuStyle071.Muted, soundCard);
            for (var idx = 0; idx < 5; idx++)
            {
                var level = idx * 25;
                var key = $"Volume{level}";
                Btn(key, $"{level}%", () => AdjustSound(soundOn, level, key), 24 + idx * 84, 151, 78, 42, volPct == level, soundCard);
            }
            Put(Tx("Ayar tüm ofis seslerine uygulanır.", "Applies to all office sounds."), 24, 205, 415, 34, 16, MenuStyle071.Muted, soundCard);
            Btn("Back", Tx("Geri", "Back"), () => Nav(StageBack), 68, 500, 350);
        }

        public void AdjustSound(bool enabled, int percent, string key)
        {
            SetAudioPrefs(enabled, percent);
            Refresh();
        }

        public virtual void Confirmation()
        {
            var shield = UiHelpers.CreatePanel("ConfirmShield", Paper, new Color(0.03f, 0.07f, 0.08f, 0.93f));
            MenuStyle071.Place(shield, 0, 0, 1280, 720);
            var card = MenuStyle071.Surface(Paper, 357, 208, 566, 278);
            var txt = Tx("Oyundan çıkılsın mı?", "Quit the game?");
            if (ConfirmAction == "title") txt = Tx("Ana menüye dönülsün mü?", "Return to the title screen?");
            if (ConfirmAction == "new") txt = Tx("Yeni şirket kurulsun mu?", "Start a new company?");
            Put(txt, 30, 27, 514, 49, 29, MenuStyle071.Ink, card);
            var warning = Tx("Kaydedilmemiş ilerleme korunmaz.", "Unsaved progress will be lost.");
            if (ConfirmAction == "new")
                warning = Tx("Mevcut kayıt, yeni vardiyayı kaydedene kadar korunur.", "Your existing save is kept until you save the new shift.");
            var wl = Put(warning, 30, 90, 506, 62, 17, MenuStyle071.Muted, card);
            wl.textWrappingMode = TextWrappingModes.Normal;
            Btn("Cancel", Tx("Vazgeç", "Cancel"), () => ConfirmAsk(""), 30, 185, 232, 46, true, card);
            Btn("Confirm", Tx("Onayla", "Confirm"), ConfirmYes, 273, 185, 255, 46, false, card);
        }

        public override void Action(string t, Action f, bool disabled = false)
        {
            base.Action(t, f, disabled);
        }

        public virtual string[] TabNames()
        {
            return new[]
            {
                Tx("İşler ve teklifler", "Jobs & offers"),
                Tx("Finans", "Finance"),
                Tx("Ekipman", "Equipment"),
                Tx("Ekip ve destek", "Team & support"),
            };
        }

        public (string title, string goal) BridgeStageCopy()
        {
            if (Sim.Phase <= 9) return (Tx("Dönem geçişi", "Period handoff"), Tx("Şirket özetini incele ve barındırmaya geç.", "Review the company handoff and enter hosting."));
            if (Sim.Phase <= 13) return (Tx("Barındırma", "Hosting"), Tx("Müşterinin uygulamasını bir sunucuya yerleştir.", "Choose a host for the customer application."));
            if (Sim.Phase <= 20) return (Tx("Altyapı ve kapasite", "Infrastructure and capacity"), Tx("Hizmet yükünü ve kapasite geçişini planla.", "Plan service load and the capacity handoff."));
            if (Sim.Phase <= 22) return (Tx("Operasyon haftası", "Operations week"), Tx("Hizmet kapasitesini ve haftalık teslimleri yönet.", "Manage service capacity and weekly deliveries."));
            if (Sim.Phase <= 25) return (Tx("Hizmet sürekliliği", "Service continuity"), Tx("Mevcut müşterinin hizmetini ve yenilemesini yönet.", "Maintain the client service and manage renewal."));
            if (Sim.Phase <= 29) return (Tx("Büyüme ve ikinci müşteri", "Growth and second client"), Tx("Yeni müşterinin yükünü mevcut hizmetle dengele.", "Balance the new workload with existing service."));
            if (Sim.Phase <= 32) return (Tx("Operatör kararı", "Operator decision"), Tx("Teknik iş yükü için operatör planını belirle.", "Choose how to staff the technical workload."));
            if (Sim.Phase <= 35) return (Tx("İkinci alan", "Second site"), Tx("Tesis yatırımı ile dış hizmeti karşılaştır.", "Compare expanding the site with outsourcing."));
            if (Sim.Phase <= 39) return (Tx("Rakip teklifi", "Rival offer"), Tx("Rakibin teklifine karşı müşteri stratejini seç.", "Choose how to respond to the competing offer."));
            if (Sim.Phase <= 42) return (Tx("Şirket hedefi", "Company objective"), Tx("Seçtiğin hedef için dönem görevlerini tamamla.", "Complete period tasks for your company objective."));
            return (Tx("Açık şirket", "Open company"), Tx("Müşteri, yatırım veya teslimat seç.", "Pick a customer, investment or delivery."));
        }

        public void BridgeSidebarLabel(Transform side, string id, string caption, int y, int h, int px, Color color)
        {
            var label = Put(caption, 18, y, 205, h, px, color, side);
            label.name = id;
            label.textWrappingMode = TextWrappingModes.Normal;
        }

        public virtual void CompanyPage()
        {
            var advanced = Sim.Phase >= 9;
            var bg = UiHelpers.CreatePanel("CompanyBg", Paper, advanced ? new Color(0.04f, 0.10f, 0.14f, 0.27f) : new Color(0.05f, 0.11f, 0.13f, 0.97f));
            MenuStyle071.Place(bg, 0, 0, 1280, 720);
            if (advanced)
            {
                var header = MenuStyle071.Surface(Paper, 28, 15, 1219, 55, new Color(0.07f, 0.17f, 0.21f, 0.86f));
                header.name = "BridgeHeader";
            }
            Mark(40, 32);
            Put(advanced ? Sim.Founder.GetString("company", "SaaSGame") : "SAASGAME    /    " + Tx("ŞİRKET MASASI", "COMPANY DESK"), 76, 23, 490, 38, 17);
            Put($"{Tx("KASA", "CASH")}     ${Sim.Cash}", 754, 24, 306, 37, 17, MenuStyle071.Lime);
            Btn("Pause", Tx("Duraklat", "Pause"), () => Nav("pause"), 945, 20, 119, 42);
            Btn("Close", Tx("Ofise dön  [Esc]", "Office  [Esc]"), () => Nav("play"), 1074, 20, 171, 42);

            var side = MenuStyle071.Surface(Paper, 28, 90, 241, 580, advanced ? new Color(0.07f, 0.17f, 0.21f, 0.84f) : new Color(0.07f, 0.15f, 0.18f, 1f));
            Put(Tx("ÇALIŞMA ALANI", "WORKSPACE"), 19, 15, 209, 33, 14, MenuStyle071.Muted, side);
            var tabs = TabNames();
            for (var i = 0; i < 4; i++)
            {
                var idx = i;
                Btn($"Tab{i}", $"{i + 1:D2}    {tabs[i]}", () => Section(idx), 13, 71 + i * 59, 215, 47, Area == i, side);
            }
            if (advanced)
            {
                var info = BridgeStageCopy();
                Put(Tx("AŞAMA", "STAGE"), 18, 428, 205, 24, 13, MenuStyle071.Gold, side);
                BridgeSidebarLabel(side, "BridgeStage", info.title, 447, 54, 17, MenuStyle071.Ink);
                BridgeSidebarLabel(side, "BridgeGoal", info.goal, 506, 70, 15, MenuStyle071.Muted);
            }
            else
            {
                Put(Tx("KURUCU OFİSİ", "FOUNDER OFFICE"), 18, 477, 205, 28, 15, MenuStyle071.Gold, side);
                Put("SaaSGame   /   0.7.1", 18, 513, 201, 28, 14, MenuStyle071.Muted, side);
            }

            var workspace = MenuStyle071.Surface(Paper, 285, 90, 962, 580, advanced ? new Color(0.06f, 0.16f, 0.20f, 0.78f) : new Color(0.10f, 0.18f, 0.20f, 1f));
            Put($"0{Area + 1}   /   {Tx("ŞİRKET MASASI", "COMPANY DESK")}", 23, 12, 580, 28, 14, MenuStyle071.Gold, workspace);
            Put(tabs[Area], 23, 41, 766, 58, 37, MenuStyle071.Ink, workspace);
            DepartmentActions(workspace);
        }

        public void DepartmentActions(RectTransform workspace)
        {
            var scrollGo = new GameObject("DepartmentScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(workspace, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            MenuStyle071.Place(scrollRt, 24, 119, 908, 431);
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            MyScroll = sr;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollRt, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 9f;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = false;
            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = contentRt;

            switch (Area)
            {
                case 0: StageActions(contentRt, false); break;
                case 1: Finance(contentRt); break;
                case 2: Equipment(contentRt); break;
                case 3: Team(contentRt); break;
            }
        }

        public TextMeshProUGUI Body(Transform outRoot, string t, int px = 17, Color? col = null)
        {
            var label = UiHelpers.CreateLabel("Body", outRoot, t, px);
            label.color = col ?? MenuStyle071.Muted;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        public void Row(Transform outRoot, string caption, string value)
        {
            var box = UiHelpers.CreatePanel("Row", outRoot, new Color(0.14f, 0.22f, 0.25f, 1f));
            var hlg = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 6, 6);
            var lab = UiHelpers.CreateLabel("Caption", box, caption, 16);
            lab.color = MenuStyle071.Muted;
            var val = UiHelpers.CreateLabel("Value", box, value, 18);
            val.color = MenuStyle071.Ink;
            val.alignment = TextAlignmentOptions.Right;
        }

        public virtual void StageActions(Transform outRoot, bool onlyTeam)
        {
            if (!onlyTeam && Sim.Phase == 0)
            {
                OpeningJobs(outRoot);
                return;
            }
            if (!onlyTeam)
            {
                var restart = UiHelpers.CreateButton("Restart", outRoot, Tx("Yeni şirket kur", "Start a company"), () => ConfirmAsk("new"));
                MenuStyle071.Paint(restart, false);
            }
            else
            {
                Body(outRoot, Tx("Bu aşamada açık bir işe alım veya görev ataması yok.", "No hiring or task assignment is available at this stage."));
            }
        }

        public virtual string OfferTerms(int index) => "";

        public void OpeningJobs(Transform outRoot)
        {
            Body(outRoot, string.Format(Tx("Bugün {0} saatin var. İlk müşterini seç.", "You have {0} hours today. Choose your first client."), Sim.Time), 20, MenuStyle071.Ink);
            var h = new GameObject("OffersRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            h.transform.SetParent(outRoot, false);
            h.GetComponent<HorizontalLayoutGroup>().spacing = 14f;
            for (var i = 0; i < Shift.Offers.Count; i++)
            {
                var idx = i;
                var offer = Shift.Offers[i];
                var tile = UiHelpers.CreatePanel($"OfferTile{i}", h.transform, new Color(0.13f, 0.22f, 0.25f, 1f));
                var v = tile.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = 10f;
                v.padding = new RectOffset(18, 18, 18, 18);
                Body(tile, i == 0 ? Tx("WEB PROJESİ", "WEB PROJECT") : Tx("UYGULAMA PROJESİ", "APP PROJECT"), 14, MenuStyle071.Gold);
                Body(tile, i == 0 ? Tx("Mahalle sitesi", "Neighbourhood website") : Tx("Klinik randevu uygulaması", "Clinic booking app"), 22, MenuStyle071.Ink);
                Body(tile, string.Format(Tx("{0} saat çalışma · Teslimde ödeme", "{0} hours of work · Paid on delivery"), offer.GetInt("hours", 3)));
                var terms = OfferTerms(i);
                if (string.IsNullOrEmpty(terms))
                    Body(tile, string.Format(Tx("Teslimden sonra {0} saat kalır.", "{0} working hours left after delivery."), Sim.Time - offer.GetInt("hours", 3)), 16);
                else
                    Body(tile, terms, 16, MenuStyle071.Gold);
                var b = UiHelpers.CreateButton($"Offer{i}", tile, string.Format(Tx("İşi al   /   ${0}", "Take job   /   ${0}"), offer.GetInt("fee", 480)), () => AcceptJob(idx));
                MenuStyle071.Paint(b, false);
            }
        }

        public virtual void AcceptJob(int i)
        {
            Sim.Offer(i);
            Refresh();
        }

        public virtual void Finance(Transform outRoot)
        {
            Body(outRoot, Tx("Tahsil edilen para kasadadır. Bekleyen teklifler gelir sayılmaz.", "Collected payments are in cash. An open offer is not revenue."), 18, MenuStyle071.Ink);
            Row(outRoot, Tx("Kullanılabilir kasa", "Cash available"), $"${Sim.Cash}");
            Row(outRoot, Tx("İlk proje tahsilatı", "First project receipt"), $"${Sim.Invoice}");
            Row(outRoot, Tx("İlk ürün satışları", "Early product sales"), $"${Sim.Sales}");
            Row(outRoot, Tx("İlk ekip vardiyasında ödenen bordro", "Payroll paid in the first team shift"), $"${Sim.PayrollPaid}");
            if (Sim.Phase >= 39 && Sim.Rival.GetDict("bill").Count > 0)
                Row(outRoot, Tx("Son yenileme faturası", "Latest renewal invoice"), $"${Sim.Rival.GetDict("bill").GetInt("invoice", 0)}");
            if (Sim.Phase >= 41)
            {
                foreach (var raw in Sim.Goal.GetList("records"))
                {
                    if (raw is Dictionary<string, object> rec)
                        Row(outRoot, string.Format(Tx("Dönem {0} • hizmet / gider", "Period {0} • service / cost"), rec.GetInt("period", 0)),
                            $"${rec.GetInt("service", 0)}   /   ${rec.GetInt("costs", 0)}");
                }
            }
        }

        public virtual void Team(Transform outRoot)
        {
            Row(outRoot, Tx("Kurucu", "Founder"), Tx("Görevde", "On duty"));
            Row(outRoot, Tx("İlk ekip • sistem uzmanı / yazılımcı", "Initial team • systems / developer"), $"{(Sim.Role ? 1 : 0)}   /   {Sim.Staff}");
            if (Sim.Phase <= 9) Row(outRoot, Tx("Destek kuyruğu", "Support queue"), Sim.Queue.ToString());
            Body(outRoot, Tx("Bu aşamadaki ekip kararları", "Team decisions at this stage"), 20, MenuStyle071.Ink);
            StageActions(outRoot, true);
        }

        public void Equipment(Transform outRoot)
        {
            var cols = new GameObject("EquipmentCols", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            cols.transform.SetParent(outRoot, false);
            cols.GetComponent<HorizontalLayoutGroup>().spacing = 18f;

            var left = new GameObject("Left", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            left.SetParent(cols.transform, false);
            var right = new GameObject("Right", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            right.SetParent(cols.transform, false);

            var entries = EquipmentGroup == 4
                ? new List<Dictionary<string, object>>
                {
                    new Dictionary<string, object> { ["name"] = Tx("Çalışma masası", "Work desk"), ["id"] = "desk" },
                    new Dictionary<string, object> { ["name"] = "PC", ["id"] = "pc" },
                    new Dictionary<string, object> { ["name"] = Tx("Kahve makinesi", "Coffee machine"), ["id"] = "coffee" },
                }
                : EquipmentCatalog.Tiers(EquipmentGroup);

            for (var i = 0; i < entries.Count; i++)
            {
                var idx = i;
                var entry = entries[i];
                var b = UiHelpers.CreateButton($"Asset{i}", left, entry.GetString("name", ""), () => ChooseAsset(idx));
                MenuStyle071.Paint(b, i == EquipmentIndex);
            }

            EquipmentIndex = Mathf.Clamp(EquipmentIndex, 0, Mathf.Max(0, entries.Count - 1));
            var chosen = entries[EquipmentIndex];
            Body(right, chosen.GetString("name", ""), 22, MenuStyle071.Ink);
            if (EquipmentGroup == 4)
            {
                Body(right, Tx("Ofis donanımı • sahne modeli. Satın alınabilir bir yükseltme değil.", "Office furnishing • scene model, not a purchasable upgrade."));
                return;
            }
            var quote = Sim.GearQuote(EquipmentGroup, EquipmentIndex);
            Body(right, string.Format(Tx("Bedel ${0}   ·   Günlük gider ${1}", "Price ${0}   ·   Daily cost ${1}"),
                chosen.GetInt("price", 0), chosen.GetInt("daily", 0)), 17, MenuStyle071.Gold);
            if (quote.GetInt("cap", 0) == 0)
                Body(right, Tx("Mevcut kurulumda çalışmaz. Eksik koşul: ", "Cannot operate in this configuration. Constraint: ") + quote.GetString("reason", ""), 16, MenuStyle071.Gold);
            else
                Body(right, string.Format(Tx("Kurulum sonrası kullanılabilir kapasite: {0}", "Usable capacity after installation: {0}"), quote.GetInt("cap", 0)));

            if (Sim.Phase == 11 && !Sim.RackOwned && !Sim.Uplink)
            {
                var allowed = quote.GetBool("allowed", false);
                if (PreviewGroup == EquipmentGroup && PreviewIndex == EquipmentIndex)
                {
                    Body(right, string.Format(Tx("Onayda kasadan ${0} düşer.", "Confirm to spend ${0} from cash."), quote.GetInt("price", 0)));
                    var b = UiHelpers.CreateButton("ConfirmInstall", right, Tx("Kurulumu onayla", "Confirm installation"), () => { ConfirmPreview(); Refresh(); });
                    MenuStyle071.Paint(b, true);
                    b.interactable = allowed;
                }
                else
                {
                    var b = UiHelpers.CreateButton("ReviewInstall", right, Tx("Kurulumu incele", "Review installation"), () => { SetPreview(EquipmentGroup, EquipmentIndex); Refresh(); });
                    MenuStyle071.Paint(b, true);
                    b.interactable = allowed;
                }
            }
            else
            {
                Body(right, Tx("Katalog önizlemesi. Satın alma, uygun hosting işi sırasında açılır.", "Catalogue preview. Purchase opens during an eligible hosting job."));
            }
        }

        public void ChooseAsset(int i)
        {
            EquipmentIndex = i;
            PreviewGroup = -1;
            Refresh();
        }
    }
}
