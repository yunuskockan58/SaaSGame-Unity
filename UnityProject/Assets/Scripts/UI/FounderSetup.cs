using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.UI
{
    /// <summary>
    /// New company / founder creation screen with TMP_InputField name inputs,
    /// specialty dropdown, jacket color picker, and scenario card.
    /// Wires ChapterSave.FounderSetupValid at load time.
    /// </summary>
    public static class FounderSetup
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        private static readonly string[] GarageCopy =
        {
            "Boş yeşil arsa · $5.000 başlangıç nakdi",
            "Duvarlarını kendi çiz, alanını ($2/m²/ay) istediğin kadar büyüt.",
            "İlk sözleşmeni seç ve şirketini kendi hızında kur.",
        };

        public static readonly Color[] Colors =
        {
            Hex("#258b81"),
            Hex("#cc633a"),
            Hex("#6261be"),
            Hex("#284667"),
        };

        static FounderSetup()
        {
            BindSaveValidator();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void BindSaveValidator()
        {
            ChapterSave.FounderSetupValid = Valid;
        }

        public static bool Valid(object pObj)
        {
            if (!(pObj is Dictionary<string, object> p) || p.Count != 4) return false;
            foreach (var key in new[] { "name", "company" })
            {
                if (!p.TryGetValue(key, out var raw) || !(raw is string s) || string.IsNullOrWhiteSpace(s) || s.Length > 24)
                    return false;
            }
            foreach (var key in new[] { "skill", "color" })
            {
                if (!p.TryGetValue(key, out var raw) || raw == null) return false;
                double num;
                if (raw is int i) num = i;
                else if (raw is long l) num = l;
                else if (raw is float f) num = f;
                else if (raw is double d) num = d;
                else return false;
                int maxVal = key == "skill" ? 2 : 3;
                if (num != Math.Floor(num) || num < 0 || num > maxVal) return false;
            }
            return true;
        }

        public static void Paint(Menu080 sc, int index)
        {
            if (sc == null || sc.FounderMesh == null || index < 0 || index >= Colors.Length) return;
            var renderers = sc.FounderMesh.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var mats = renderers[r].materials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name.StartsWith("jacket", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[i].color = Colors[index];
                        changed = true;
                    }
                }
                if (changed) renderers[r].materials = mats;
            }
        }

        public static TMP_InputField Field(Menu080 sc, Transform parent, string title, string id, float y)
        {
            sc.Put(title, 30, Mathf.RoundToInt(y), 460, 25, 15, MenuStyle071.Muted, parent);

            var box = UiHelpers.CreatePanel(id, parent, Hex("#E5EBF2"));
            MenuStyle071.ApplyBoxBorder(box.gameObject, Hex("#9EB0C4"), false);
            MenuStyle071.Place(box, 30, y + 28, 466, 45);

            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            textArea.SetParent(box, false);
            textArea.anchorMin = Vector2.zero;
            textArea.anchorMax = Vector2.one;
            textArea.offsetMin = new Vector2(12, 6);
            textArea.offsetMax = new Vector2(-12, -6);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            textGo.transform.SetParent(textArea, false);
            textGo.fontSize = 19;
            textGo.color = Hex("#1E293B");
            textGo.alignment = TextAlignmentOptions.MidlineLeft;
            textGo.rectTransform.anchorMin = Vector2.zero;
            textGo.rectTransform.anchorMax = Vector2.one;
            textGo.rectTransform.offsetMin = Vector2.zero;
            textGo.rectTransform.offsetMax = Vector2.zero;

            var input = box.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = textArea;
            input.textComponent = textGo;
            input.characterLimit = 24;
            input.caretColor = Hex("#1E293B");
            input.selectionColor = Hex("#36537E33");
            return input;
        }

        private static TMP_Dropdown CreateDropdown(Transform parent, string id, string[] options, float x, float y, float w, float h)
        {
            var box = UiHelpers.CreatePanel(id, parent, MenuStyle071.GlassSoft);
            MenuStyle071.ApplyBoxBorder(box.gameObject, MenuStyle071.Border, true);
            MenuStyle071.Place(box, x, y, w, h);

            var caption = UiHelpers.CreateLabel("Label", box, options.Length > 0 ? options[0] : "", 14);
            caption.color = Hex("#1E293B");
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.offsetMin = new Vector2(12, 0);
            caption.rectTransform.offsetMax = new Vector2(-28, 0);

            var dd = box.gameObject.AddComponent<TMP_Dropdown>();
            dd.captionText = caption;
            dd.options.Clear();
            for (int i = 0; i < options.Length; i++)
                dd.options.Add(new TMP_Dropdown.OptionData(options[i]));
            dd.value = 0;
            dd.RefreshShownValue();
            return dd;
        }

        private static string DrawChoices(Menu080 sc, TextMeshProUGUI info)
        {
            var panel = MenuStyle071.Surface(sc.Paper, 784, 34, 470, 652, Hex("#D8E0EAF5"));
            sc.Put(DisplayText.L("Başlangıç"), 22, 14, 430, 47, 26, MenuStyle071.Ink, panel);

            const string id = "garage";
            var config = StartingScenarios.Entry(id);
            string title = sc.Tx("Sıfırdan Başlangıç", "Fresh Start");
            string difficulty = sc.Tx("Boş Yeşil Arsa", "Empty Green Lot");

            var cardBtn = UiHelpers.CreateButton("Scenario_" + id, panel, "", () =>
            {
                if (info != null) info.text = "";
            });
            var cardRt = cardBtn.GetComponent<RectTransform>();
            MenuStyle071.Place(cardRt, 17, 76, 436, 210);
            MenuStyle071.ApplyButtonColors(cardBtn, Hex("#CBE3D4"), Hex("#EEF3F8"), Hex("#CBE3D4"), MenuStyle071.GlassSoft, Hex("#36537E"), Hex("#1E293B"), MenuStyle071.Muted, 14, false);

            sc.ManagementMenu.BoardLine(sc, cardRt, "ScenarioName0", title, 15, 12, 292, 31, 22, Hex("#1E293B"));
            var price = sc.ManagementMenu.BoardLine(sc, cardRt, "ScenarioCash0", $"${config.GetInt("cash", 5000)}", 304, 12, 115, 31, 21, Hex("#14532D"));
            if (price != null) price.alignment = TextAlignmentOptions.Right;
            sc.ManagementMenu.BoardLine(sc, cardRt, "ScenarioMode0", difficulty + "   ✓ " + sc.Tx("Seçili", "Selected"), 15, 48, 404, 24, 15, Hex("#14532D"));
            for (int j = 0; j < GarageCopy.Length; j++)
            {
                sc.ManagementMenu.BoardLine(sc, cardRt, $"ScenarioCopy0_{j}", DisplayText.L(GarageCopy[j]), 15, 80 + 28 * j, 405, 26, 15, j == 0 ? Hex("#1E293B") : Hex("#475569"));
            }

            var tip = MenuStyle071.Surface(panel, 17, 308, 436, 156, Hex("#E5EBF2"));
            sc.ManagementMenu.BoardLine(sc, tip, "EmptyLotTipTitle", sc.Tx("Tek Tip Alan Gideri · 4 Bölme Türü", "Uniform Area Rent · 4 Partition Types"), 16, 12, 404, 26, 16, Hex("#14532D"));
            sc.ManagementMenu.BoardLine(sc, tip, "EmptyLotTipLine0", sc.Tx("• Kapalı her 1 m² = $2 / ay kira", "• Every enclosed 1 m² = $2 / month rent"), 16, 46, 404, 24, 14, Hex("#1E293B"));
            sc.ManagementMenu.BoardLine(sc, tip, "EmptyLotTipLine1", sc.Tx("• Standart ($25), Yarı Cam ($55), Tam Cam ($90)", "• Standard ($25), Half-Glass ($55), Full Glass ($90)"), 16, 76, 404, 24, 14, Hex("#475569"));
            sc.ManagementMenu.BoardLine(sc, tip, "EmptyLotTipLine2", sc.Tx("• Yalıtımlı Teknik ($75) · Sunucu odası yalıtımı", "• Insulated Tech ($75) · Server room isolation"), 16, 106, 404, 24, 14, Hex("#475569"));
            return id;
        }

        public static void Draw(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            if (sc.CreationCam == null)
            {
                var camGo = new GameObject("CreationCam");
                camGo.transform.SetParent(sc.transform, false);
                sc.CreationCam = camGo.AddComponent<Camera>();
            }
            if (sc.Person != null)
            {
                sc.Person.transform.position = new Vector3(0.3f, 0f, 1.5f);
                sc.Person.transform.rotation = Quaternion.Euler(0f, 0.2f * Mathf.Rad2Deg, 0f);
                Vector3 focus = sc.Person.transform.position + new Vector3(-0.08f, 0.91f, 0f);
                sc.CreationCam.transform.position = focus + new Vector3(0f, 0.25f, 2.3f);
                sc.CreationCam.fieldOfView = 56f;
                sc.CreationCam.transform.LookAt(focus);
                sc.SetActiveCamera(sc.CreationCam);
            }
            if (sc.FounderAnimator != null) sc.FounderAnimator.Play("Idle");

            var panel = MenuStyle071.Surface(sc.Paper, 26, 34, 526, 652, Hex("#D8E0EAF5"));
            sc.Put(sc.Tx("YENİ ŞİRKET", "NEW COMPANY"), 30, 22, 460, 29, 16, MenuStyle071.Lime, panel);
            sc.Put(sc.Tx("Kurucunu oluştur", "Create your founder"), 30, 59, 470, 54, 34, MenuStyle071.Ink, panel);

            var company = Field(sc, panel, sc.Tx("Şirket adı", "Company name"), "CompanyName", 124);
            var founder = Field(sc, panel, sc.Tx("Kurucunun adı", "Founder name"), "FounderName", 213);

            sc.Put(sc.Tx("Uzmanlık", "Specialty"), 30, 308, 460, 25, 15, MenuStyle071.Muted, panel);
            var skill = CreateDropdown(panel, "Specialty", new[]
            {
                sc.Tx("Danışman  ·  Müşteri işleri +%15", "Consultant  ·  Client jobs +15%"),
                sc.Tx("Yazılımcı  ·  Ürün ve özellikler +%25", "Developer  ·  Product and features +25%"),
                sc.Tx("Sistemci  ·  Destek +%35", "Systems  ·  Support +35%"),
            }, 30, 338, 466, 44);

            sc.Put(sc.Tx("Ceket rengi", "Jacket colour"), 30, 404, 460, 25, 15, MenuStyle071.Muted, panel);
            int selectedColor = 0;
            var swatchButtons = new Button[Colors.Length];
            void UpdateSwatches()
            {
                for (int k = 0; k < swatchButtons.Length; k++)
                {
                    if (swatchButtons[k] == null) continue;
                    bool sel = k == selectedColor;
                    MenuStyle071.ApplyBoxBorder(swatchButtons[k].gameObject, sel ? Hex("#36537E") : Hex("#9EB0C4"), false);
                }
            }
            for (int i = 0; i < Colors.Length; i++)
            {
                int cap = i;
                var sw = UiHelpers.CreateButton($"Jacket{i}", panel, "", () =>
                {
                    selectedColor = cap;
                    Paint(sc, cap);
                    UpdateSwatches();
                });
                sw.GetComponent<Image>().color = Colors[i];
                MenuStyle071.Place(sw.GetComponent<RectTransform>(), 30 + i * 119, 435, 109, 46);
                swatchButtons[i] = sw;
            }
            Paint(sc, 0);
            UpdateSwatches();

            var info = sc.Put("", 30, 508, 477, 29, 16, MenuStyle071.Gold, panel);
            string scenarioId = DrawChoices(sc, info);

            company.onValueChanged.AddListener(_ => info.text = "");
            founder.onValueChanged.AddListener(_ => info.text = "");

            sc.Btn("Back", sc.Tx("Geri", "Back"), () => sc.Nav("title"), 30, 565, 111, 53, false, panel);
            sc.Btn("Found", sc.Tx("Şirketi kur", "Found company"), () =>
            {
                var profile = new Dictionary<string, object>
                {
                    ["name"] = founder.text.Trim(),
                    ["company"] = company.text.Trim(),
                    ["skill"] = skill.value,
                    ["color"] = selectedColor,
                };
                if (!Valid(profile))
                {
                    info.text = sc.Tx("Şirket ve kurucu adını gir.", "Enter both names.");
                    return;
                }
                sc.BeginOffice(profile, scenarioId, true);
            }, 155, 565, 341, 53, true, panel);

            company.Select();
            company.ActivateInputField();
        }
    }
}
