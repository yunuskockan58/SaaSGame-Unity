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
    /// specialty dropdown, jacket color picker, and the starting conditions.
    /// Wires ChapterSave.FounderSetupValid at load time.
    /// </summary>
    public static class FounderSetup
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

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

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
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
                NodeHelpers.SetGltfTint(renderers[r], Colors[index], "jacket");
            }
        }

        public static TMP_InputField Field(Menu080 sc, Transform parent, string title, string id, float y)
        {
            sc.Put(title, 30, Mathf.RoundToInt(y), 460, 25, 15, MenuStyle071.Muted, parent);

            var box = UiHelpers.CreatePanel(id, parent, Hex("#FFFFFF"));
            MenuStyle071.ApplyBoxBorder(box.gameObject, Hex("#D3D9E3"), false);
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
            textGo.color = Hex("#1F2430");
            textGo.alignment = TextAlignmentOptions.MidlineLeft;
            textGo.rectTransform.anchorMin = Vector2.zero;
            textGo.rectTransform.anchorMax = Vector2.one;
            textGo.rectTransform.offsetMin = Vector2.zero;
            textGo.rectTransform.offsetMax = Vector2.zero;

            var input = box.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = textArea;
            input.textComponent = textGo;
            input.characterLimit = 24;
            input.caretColor = Hex("#1F2430");
            input.selectionColor = Hex("#2F6FD033");
            return input;
        }

        private static TMP_Dropdown CreateDropdown(Transform parent, string id, string[] options, float x, float y, float w, float h)
        {
            var dd = UiHelpers.CreateDropdown(parent, id, options, MenuStyle071.GlassSoft, MenuStyle071.Border, Hex("#1F2430"), 16);
            MenuStyle071.ApplyBoxBorder(dd.gameObject, MenuStyle071.Border, true);
            MenuStyle071.Place(dd.GetComponent<RectTransform>(), x, y, w, h);
            dd.SetValueWithoutNotify(0);
            dd.RefreshShownValue();
            return dd;
        }

        public static void Draw(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            if (sc.CreationCam == null)
            {
                var camGo = new GameObject("CreationCam");
                camGo.transform.SetParent(sc.transform, false);
                sc.CreationCam = camGo.AddComponent<Camera>();
                RenderLook.Grade(sc.CreationCam);
            }
            if (sc.Person != null)
            {
                sc.Person.transform.position = new Vector3(0.3f, 0f, 1.5f);
                sc.Person.transform.rotation = Quaternion.Euler(0f, 0.2f * Mathf.Rad2Deg, 0f);
                Vector3 focus = sc.Person.transform.position + new Vector3(-0.08f, 0.91f, 0f);
                // The card covers the left half, so the founder stands in the middle of the free right half.
                focus += new Vector3(1.02f, 0f, 0f);
                sc.CreationCam.transform.position = focus + new Vector3(0f, 0.25f, 2.3f);
                sc.CreationCam.fieldOfView = 56f;
                sc.CreationCam.transform.LookAt(focus);
                sc.SetActiveCamera(sc.CreationCam);
            }
            if (sc.FounderAnimator != null) sc.FounderAnimator.Play("Idle");

            var panel = MenuStyle071.Surface(sc.Paper, 64, 42, 526, 636, Hex("#FAFBFCF7"));
            panel.name = "FounderCard";
            UiDensity.Keep(panel);
            sc.Put(sc.Tx("YENİ ŞİRKET", "NEW COMPANY"), 30, 20, 460, 26, 15, MenuStyle071.Lime, panel);
            sc.Put(sc.Tx("Kurucunu oluştur", "Create your founder"), 30, 44, 470, 48, 32, MenuStyle071.Ink, panel);

            var company = Field(sc, panel, sc.Tx("Şirket adı", "Company name"), "CompanyName", 104);
            var founder = Field(sc, panel, sc.Tx("Kurucunun adı", "Founder name"), "FounderName", 188);

            sc.Put(sc.Tx("Uzmanlık", "Specialty"), 30, 272, 460, 25, 15, MenuStyle071.Muted, panel);
            var skill = CreateDropdown(panel, "Specialty", new[]
            {
                sc.Tx("Danışman  ·  Müşteri işleri +%15", "Consultant  ·  Client jobs +15%"),
                sc.Tx("Yazılımcı  ·  Ürün ve özellikler +%25", "Developer  ·  Product and features +25%"),
                sc.Tx("Sistemci  ·  Destek +%35", "Systems  ·  Support +35%"),
            }, 30, 300, 466, 46);

            sc.Put(sc.Tx("Ceket rengi", "Jacket colour"), 30, 358, 460, 25, 15, MenuStyle071.Muted, panel);
            int selectedColor = 0;
            var swatchButtons = new Button[Colors.Length];
            void UpdateSwatches()
            {
                for (int k = 0; k < swatchButtons.Length; k++)
                {
                    if (swatchButtons[k] == null) continue;
                    bool sel = k == selectedColor;
                    MenuStyle071.ApplyBoxBorder(swatchButtons[k].gameObject, sel ? Hex("#2F6FD0") : Hex("#D3D9E3"), false);
                    var mark = swatchButtons[k].GetComponentInChildren<TextMeshProUGUI>();
                    if (mark != null) mark.text = sel ? "√" : "";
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
                var mark = sw.GetComponentInChildren<TextMeshProUGUI>();
                if (mark != null) { mark.color = Color.white; mark.fontSize = 22; }
                MenuStyle071.Place(sw.GetComponent<RectTransform>(), 30 + i * 119, 386, 109, 42);
                swatchButtons[i] = sw;
            }
            Paint(sc, 0);
            UpdateSwatches();

            var start = MenuStyle071.Surface(panel, 30, 446, 466, 68, Hex("#E6F1EA"));
            start.name = "StartCard";
            sc.ManagementMenu.BoardLine(sc, start, "StartCash", string.Format(sc.Tx("${0} ve boş bir arsayla başlıyorsun.", "You start with ${0} and an empty lot."), CompanyStart.Cash), 16, 8, 434, 28, 17, Hex("#14532D"));
            sc.ManagementMenu.BoardLine(sc, start, "StartText", sc.Tx("Ofisini kendin çizer, ilk işini kendin seçersin.", "Draw your own office and pick your first job."), 16, 36, 434, 24, 15, Hex("#414A5C"));

            var info = sc.Put("", 30, 522, 466, 28, 16, MenuStyle071.Gold, panel);

            company.onValueChanged.AddListener(_ => info.text = "");
            founder.onValueChanged.AddListener(_ => info.text = "");

            sc.Btn("Back", sc.Tx("Geri", "Back"), () => sc.Nav("title"), 30, 558, 111, 53, false, panel);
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
                sc.BeginOffice(profile, true);
            }, 155, 558, 341, 53, true, panel);

            company.Select();
            company.ActivateInputField();
        }
    }
}
