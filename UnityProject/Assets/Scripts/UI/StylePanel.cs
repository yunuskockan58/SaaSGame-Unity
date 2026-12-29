using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Office;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Translucent customization card for floor, wall, and lighting picks.
    /// Opens from Build mode (B) via the Style / Look button.
    /// </summary>
    public static class StylePanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color CardBg = Hex("#D8E0EAF5");
        public static readonly Color BtnIdle = Hex("#E5EBF2");
        public static readonly Color BtnActive = Hex("#162a34f5");
        public static readonly Color Teal = Hex("#83dbc7");

        private static TextMeshProUGUI Label(Menu080 sc, Transform parent, string id, string text, float x, float y, float w, float h, int px, Color color)
        {
            var n = sc.Put(text, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), px, color, parent);
            if (n != null) n.name = id;
            return n;
        }

        private static Button ChoiceButton(Menu080 sc, Transform parent, string btnId, string category, Dictionary<string, object> entry, bool selected, float x, float y, float w, float h)
        {
            string id = entry.GetString("id", "");
            string caption = sc.Tx(entry.GetString("name_tr", id), entry.GetString("name_en", id));
            Color swColor = Hex(entry.GetString("swatch", "#ffffff"));

            var b = UiHelpers.CreateButton(btnId, parent, "", () =>
            {
                if (OfficeStyle.SetChoice(sc.Sim, category, id))
                {
                    sc.ApplyOfficeStyle();
                    sc.Refresh();
                }
            });
            MenuStyle071.Place(b.GetComponent<RectTransform>(), x, y, w, h);
            MenuStyle071.ApplyButtonColors(
                b,
                selected ? BtnActive : BtnIdle,
                Hex("#1f2a38f0"),
                Hex("#263445f5"),
                BtnIdle,
                selected ? Teal : Hex("#ffffff24"),
                selected ? MenuStyle071.Lime : MenuStyle071.Ink,
                MenuStyle071.Muted,
                13,
                false);

            const float swSize = 18f;
            var swFrame = UiHelpers.CreatePanel(btnId + "_SwatchBorder", b.transform, selected ? Teal : Hex("#8fa6a8a0"));
            swFrame.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(swFrame, 7, Mathf.Floor((h - swSize) * 0.5f), swSize, swSize);
            var sw = UiHelpers.CreatePanel(btnId + "_Swatch", swFrame, swColor);
            sw.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(sw, 1, 1, swSize - 2f, swSize - 2f);

            var lbl = MenuStyle071.Label(b.transform, caption, 13, selected ? MenuStyle071.Lime : MenuStyle071.Ink);
            lbl.name = btnId + "_Label";
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            lbl.overflowMode = TextOverflowModes.Ellipsis;
            MenuStyle071.Place(lbl.rectTransform, swSize + 13f, 3, w - swSize - 19f, h - 6);
            return b;
        }

        public static void Draw(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            const float cardW = 446f, cardH = 396f, cardX = 812f, cardY = 92f;

            var card = MenuStyle071.Surface(sc.Paper, cardX, cardY, cardW, cardH, CardBg);
            card.name = "OfficeStylePanel";
            MenuStyle071.ApplyBoxBorder(card.gameObject, Hex("#ffffff2e"), false);

            Label(sc, card, "StylePanelTitle", sc.Tx("Ofis Stili ve Görünüm", "Office Style & Look"), 16, 10, 350, 26, 19, MenuStyle071.Ink);
            var closeBtn = sc.Btn("StyleCloseBtn", "×", () => sc.ToggleStylePanel(false), Mathf.RoundToInt(cardW - 48), 8, 34, 28, false, card);
            var closeTmp = closeBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (closeTmp != null) closeTmp.alignment = TextAlignmentOptions.Center;

            Label(sc, card, "StyleCostNote", sc.Tx("Tüm seçenekler $0 kozmetik · Ekonomi ve hıza etkisi yok", "All options are $0 cosmetic · No effect on economy or speed"), 16, 37, cardW - 32, 18, 12, Teal);

            var cur = OfficeStyle.Current(sc.Sim.OfficeStyle);
            string curFloor = cur.GetString("floor", "");
            string curWall = cur.GetString("wall", "");
            string curLight = cur.GetString("lighting", "");

            const float innerW = cardW - 32f, gap = 8f, fh = 36f;
            float fw = Mathf.Floor((innerW - gap) * 0.5f);

            // Floor (2x2)
            float fy = 63f;
            Label(sc, card, "StyleFloorHeading", sc.Tx("ZEMİN", "FLOOR"), 16, fy, innerW, 18, 12, MenuStyle071.Gold);
            var floors = OfficeStyle.Options("floor");
            for (int i = 0; i < floors.Count; i++)
            {
                if (!(floors[i] is Dictionary<string, object> e)) continue;
                string eid = e.GetString("id", "");
                int col = i % 2, row = i / 2;
                ChoiceButton(sc, card, "StyleFloor_" + eid, "floor", e, curFloor == eid, 16 + col * (fw + gap), fy + 20 + row * (fh + 6), fw, fh);
            }

            // Wall (2x2)
            float wy = 169f;
            Label(sc, card, "StyleWallHeading", sc.Tx("DUVAR RENGİ", "WALL COLOR"), 16, wy, innerW, 18, 12, MenuStyle071.Gold);
            var walls = OfficeStyle.Options("wall");
            for (int i = 0; i < walls.Count; i++)
            {
                if (!(walls[i] is Dictionary<string, object> e)) continue;
                string eid = e.GetString("id", "");
                int col = i % 2, row = i / 2;
                ChoiceButton(sc, card, "StyleWall_" + eid, "wall", e, curWall == eid, 16 + col * (fw + gap), wy + 20 + row * (fh + 6), fw, fh);
            }

            // Lighting (3 across)
            float ly = 275f;
            Label(sc, card, "StyleLightHeading", sc.Tx("AYDINLATMA SICAKLIĞI", "LIGHTING TEMPERATURE"), 16, ly, innerW, 18, 12, MenuStyle071.Gold);
            var lights = OfficeStyle.Options("lighting");
            float lw = Mathf.Floor((innerW - gap * 2f) / 3f);
            for (int i = 0; i < lights.Count; i++)
            {
                if (!(lights[i] is Dictionary<string, object> e)) continue;
                string eid = e.GetString("id", "");
                ChoiceButton(sc, card, "StyleLight_" + eid, "lighting", e, curLight == eid, 16 + i * (lw + gap), ly + 20, lw, fh);
            }

            // Footer
            const float footY = 346f;
            bool isDef = OfficeStyle.IsDefault(sc.Sim.OfficeStyle);
            var resetBtn = sc.Btn("StyleResetBtn", sc.Tx("Varsayılana Dön", "Reset to Default"), () =>
            {
                OfficeStyle.ResetDefault(sc.Sim);
                sc.ApplyOfficeStyle();
                sc.Refresh();
            }, 16, Mathf.RoundToInt(footY), 186, 36, false, card);
            var rTmp = resetBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (rTmp != null) rTmp.alignment = TextAlignmentOptions.Center;
            resetBtn.interactable = !isDef;

            string statusTxt = isDef ? sc.Tx("Varsayılan görünüm", "Default look") : sc.Tx("Özel stil aktif ($0)", "Custom style active ($0)");
            var statusLbl = Label(sc, card, "StyleStatusLbl", statusTxt, 210, footY + 7, cardW - 226, 22, 13, isDef ? MenuStyle071.Muted : MenuStyle071.Lime);
            if (statusLbl != null) statusLbl.alignment = TextAlignmentOptions.Right;
        }
    }
}
