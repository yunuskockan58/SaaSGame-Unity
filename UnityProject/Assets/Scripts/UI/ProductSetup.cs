using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// The one screen where the player makes the first product their own: name, logo, purpose and audience.
    /// Opened again later it only changes the name and the logo.
    /// </summary>
    public sealed class ProductSetup
    {
        public const string Panel = "ProductSetupOverlay";

        private static readonly Color[] Colors =
        {
            MenuStyle071.Hex("#2F6FD0"), MenuStyle071.Hex("#1F8A5B"), MenuStyle071.Hex("#C2510C"), MenuStyle071.Hex("#6D45C4"),
            MenuStyle071.Hex("#B4306B"), MenuStyle071.Hex("#0F766E"), MenuStyle071.Hex("#97700F"), MenuStyle071.Hex("#334155"),
        };
        private static readonly int[] ThemeIcons = { 0, 1, 2, 3 };

        private Shift _sim;
        private string _name, _theme, _audience;
        private int _icon, _color, _turn;
        private bool _edit;

        public bool IsOpen(Menu080 sc) => _sim != null && _sim == sc.Sim;

        public void Open(Menu080 sc)
        {
            if (sc.LaunchPending()) return;
            _edit = sc.Sim.Product;
            if (!_edit && (sc.Sim.Phase != 2 || sc.Sim.Cash < 180)) return;
            var own = ProductIdentity.Read(sc.Sim.State) ?? new Dictionary<string, object>();
            _name = own.GetString("name", "");
            _icon = own.GetInt("icon", 0);
            _color = own.GetInt("color", 0);
            _theme = own.GetString("theme", ProductIdentity.Themes[0]);
            _audience = own.GetString("audience", ProductIdentity.Audiences[0]);
            _turn = 0;
            _sim = sc.Sim;
            sc.Refresh();
        }

        public void Close(Menu080 sc)
        {
            Dismiss();
            sc.Refresh();
        }

        /// <summary>A focused text box would keep the old page on screen, so it has to let go first.</summary>
        private void Dismiss()
        {
            _sim = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void Save(Menu080 sc)
        {
            var name = ProductIdentity.Clean(_name);
            if (!ProductIdentity.Set(sc.Sim.State, name == "" ? ProductIdentity.Suggest(_theme, _turn) : name, _icon, _color, _theme, _audience)) return;
            Dismiss();
            if (!_edit && !OfficeClock.Available(sc.Sim.State, "product"))
            {
                sc.NotifyOffice(sc.Tx("Ürünün kaydedildi. Bugün 3 saat kalmadı, yarın başlayabilirsin.", "Your product is saved. Less than 3 hours are left today; start tomorrow."));
                sc.Refresh();
            }
            else if (_edit) sc.Refresh();
            else sc.Order("product");
        }

        public void Keys(Menu080 sc)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Close(sc);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Save(sc);
        }

        public static string ThemeName(Menu080 sc, string theme) => theme switch
        {
            "table" => sc.Tx("Restoran rezervasyonu", "Restaurant bookings"),
            "clinic" => sc.Tx("Klinik takvimi", "Clinic calendar"),
            "gym" => sc.Tx("Spor salonu üyeliği", "Gym memberships"),
            _ => sc.Tx("Kuaför randevusu", "Salon appointments"),
        };

        private static (string title, string wish) AudienceText(Menu080 sc, string audience) => audience switch
        {
            "growing" => (sc.Tx("Büyüyen şirket", "Growing company"), sc.Tx("Hız ister. Ödemesi ve soruları ortalama.", "Wants speed. Average pay, average support.")),
            "corporate" => (sc.Tx("Kurumsal", "Corporate"), sc.Tx("Güvenlik ister. %25 fazla öder, geç gelir, hata affetmez.", "Wants security. Pays 25% more, comes late, forgives little.")),
            _ => (sc.Tx("Küçük işletme", "Small business"), sc.Tx("Kolaylık ister. Çabuk gelir, %10 az öder, çok soru sorar.", "Wants simplicity. Comes fast, pays 10% less, asks a lot.")),
        };

        /// <summary>Draws the saved logo. False while the player has not chosen one.</summary>
        public static bool Logo(Menu080 sc, Transform parent, float x, float y, float size)
        {
            var own = ProductIdentity.Read(sc.Sim.State);
            if (own == null) return false;
            Logo(parent, own.GetInt("icon", 0), own.GetInt("color", 0), x, y, size);
            return true;
        }

        private static RectTransform Logo(Transform parent, int icon, int color, float x, float y, float size)
        {
            var tile = UiHelpers.CreatePanel("ProductLogo", parent, Colors[color]);
            var image = tile.GetComponent<Image>();
            MenuStyle071.ApplyRounded(image);
            image.raycastTarget = false;
            MenuStyle071.Place(tile, x, y, size, size);
            var drawn = Mathf.RoundToInt(size * 0.72f);
            var art = OfficeIcon.Create(tile, "logo_" + icon, drawn, false);
            MenuStyle071.Place(art, (size - drawn) * 0.5f, (size - drawn) * 0.5f, drawn, drawn);
            return tile;
        }

        private static Button Choice(Transform parent, string id, bool chosen, Action pick, float x, float y, float w, float h)
        {
            var b = UiHelpers.CreateButton(id, parent, "", pick);
            MenuStyle071.Place(b.GetComponent<RectTransform>(), x, y, w, h);
            MenuStyle071.ApplyButtonColors(b, chosen ? MenuStyle071.Hex("#DCE8FA") : Color.white, MenuStyle071.Hex("#EEF3FB"), MenuStyle071.Hex("#DCE8FA"),
                chosen ? MenuStyle071.Hex("#DCE8FA") : MenuStyle071.Hex("#F1F3F7"), chosen ? MenuStyle071.Accent : MenuStyle071.Border, MenuStyle071.Ink, MenuStyle071.Muted, 15, false);
            return b;
        }

        public void Draw(Menu080 sc)
        {
            if (sc.Paper == null) return;
            var guard = UiHelpers.CreatePanel(Panel, sc.Paper, MenuStyle071.Hex("#1F243066"));
            MenuStyle071.Place(guard, 0, 0, 1280, 720);
            var card = MenuStyle071.Surface(guard, 150, 50, 980, 620);
            card.name = "ProductSetupCard";
            var line = (Action<string, string, float, float, float, float, int, Color, Transform>)((id, text, x, y, w, h, size, color, parent) =>
                sc.ManagementMenu.BoardLine(sc, parent, id, text, x, y, w, h, size, color).raycastTarget = false);

            line("SetupTitle", _edit ? sc.Tx("Ürününün adı ve logosu", "Your product's name and logo") : sc.Tx("Kendi ürününü kur", "Build your own product"), 30, 18, 620, 42, 30, MenuStyle071.Ink, card);
            line("SetupIntro", _edit ? sc.Tx("Yeni ad ve logo her ekranda hemen görünür.", "The new name and logo show on every screen right away.")
                : sc.Tx("Müşterilerin seni bu adla tanıyacak. Adı ve logoyu sonra da değiştirebilirsin.", "Customers will know you by it. You can change the name and logo later."), 30, 62, 900, 26, 16, MenuStyle071.Muted, card);

            // Left: name and logo.
            var suggestion = ProductIdentity.Suggest(_theme, _turn);
            var field = FounderSetup.Field(sc, card, sc.Tx("Ürünün adı", "Product name"), "ProductNameField", 102);
            MenuStyle071.Place((RectTransform)field.transform, 30, 130, 300, 45);
            field.characterLimit = ProductIdentity.NameLimit;
            var hint = UiHelpers.CreateLabel("Placeholder", field.textViewport, suggestion, 19);
            hint.color = MenuStyle071.Hex("#8A93A3");
            hint.alignment = TextAlignmentOptions.MidlineLeft;
            hint.rectTransform.anchorMin = Vector2.zero;
            hint.rectTransform.anchorMax = Vector2.one;
            hint.rectTransform.offsetMin = hint.rectTransform.offsetMax = Vector2.zero;
            field.placeholder = hint;
            field.SetTextWithoutNotify(_name);

            sc.Btn("SetupSuggest", sc.Tx("Ad öner", "Suggest"), () =>
            {
                if (_name == suggestion) _turn++;
                _name = ProductIdentity.Suggest(_theme, _turn);
                sc.Refresh();
            }, 342, 130, 124, 45, false, card);

            sc.Put(sc.Tx("Logo", "Logo"), 30, 192, 430, 25, 15, MenuStyle071.Muted, card);
            for (var i = 0; i < ProductIdentity.IconCount; i++)
            {
                var pick = i;
                var b = Choice(card, "LogoIcon" + i, i == _icon, () => { _icon = pick; sc.Refresh(); }, 30 + i % 6 * 74, 220 + i / 6 * 74, 66, 66);
                MenuStyle071.Place(OfficeIcon.Create(b.transform, "logo_" + i, 40), 13, 13, 40, 40);
            }
            for (var i = 0; i < ProductIdentity.ColorCount; i++)
            {
                var pick = i;
                var b = UiHelpers.CreateButton("LogoColor" + i, card, i == _color ? "√" : "", () => { _color = pick; sc.Refresh(); });
                MenuStyle071.Place(b.GetComponent<RectTransform>(), 30 + i * 55.4f, 374, 47, 40);
                MenuStyle071.ApplyButtonColors(b, Colors[i], Color.Lerp(Colors[i], Color.white, 0.15f), Colors[i], Colors[i], i == _color ? MenuStyle071.Ink : Color.clear, Color.white, Color.white, 20, false);
            }

            var preview = MenuStyle071.Surface(card, 30, 432, 436, 100, MenuStyle071.WorkInset);
            Logo(preview, _icon, _color, 16, 16, 68);
            var shown = sc.ManagementMenu.BoardLine(sc, preview, "SetupPreviewName", ProductIdentity.Clean(_name) == "" ? suggestion : ProductIdentity.Clean(_name), 100, 17, 320, 38, 26, MenuStyle071.Ink);
            line("SetupPreviewTheme", ThemeName(sc, _theme) + "  ·  v1.0", 100, 56, 320, 26, 16, MenuStyle071.Muted, preview);
            field.onValueChanged.AddListener(text =>
            {
                _name = text;
                var clean = ProductIdentity.Clean(text);
                shown.text = clean == "" ? suggestion : clean;
            });

            // Right: purpose and audience. Both are settled once the product exists.
            var settled = _edit && ProductIdentity.Chosen(sc.Sim.State);
            sc.Put(sc.Tx("Ne işe yarıyor?", "What is it for?"), 506, 102, 440, 25, 15, MenuStyle071.Muted, card);
            for (var i = 0; i < ProductIdentity.Themes.Length; i++)
            {
                var theme = ProductIdentity.Themes[i];
                var icon = ThemeIcons[i];
                var b = Choice(card, "Theme_" + theme, theme == _theme, () =>
                {
                    if (_icon == Array.IndexOf(ProductIdentity.Themes, _theme)) _icon = icon;
                    if (_name == suggestion) _name = "";
                    _theme = theme;
                    _turn = 0;
                    sc.Refresh();
                }, 506 + i % 2 * 224, 130 + i / 2 * 66, 216, 58);
                b.interactable = !settled;
                MenuStyle071.Place(OfficeIcon.Create(b.transform, "logo_" + icon, 28), 12, 15, 28, 28);
                line("ThemeName_" + theme, ThemeName(sc, theme), 48, 19, 162, 28, 15, MenuStyle071.Ink, b.transform);
            }
            sc.Put(sc.Tx("Kime satıyorsun?", "Who do you sell to?"), 506, 276, 440, 25, 15, MenuStyle071.Muted, card);
            for (var i = 0; i < ProductIdentity.Audiences.Length; i++)
            {
                var audience = ProductIdentity.Audiences[i];
                var text = AudienceText(sc, audience);
                var b = Choice(card, "Audience_" + audience, audience == _audience, () => { _audience = audience; sc.Refresh(); }, 506, 304 + i * 77, 440, 69);
                b.interactable = !settled;
                line("AudienceName_" + audience, text.title, 16, 8, 408, 28, 18, MenuStyle071.Ink, b.transform);
                line("AudienceWish_" + audience, text.wish, 16, 36, 408, 25, 15, MenuStyle071.Muted, b.transform);
            }

            if (!_edit) line("SetupTerms", sc.Tx("3 saatlik iş  ·  $180 iş bitince ödenir", "3 hours of work  ·  $180 is paid on completion"), 30, 556, 430, 40, 16, MenuStyle071.Gold, card);
            sc.Btn("SetupCancel", sc.Tx("Vazgeç", "Cancel"), () => Close(sc), 506, 552, 140, 48, false, card);
            sc.Btn("SetupSave", _edit ? sc.Tx("Kaydet", "Save") : sc.Tx("Geliştirmeye başla", "Start building"), () => Save(sc), 658, 552, 288, 48, true, card);
        }
    }
}
