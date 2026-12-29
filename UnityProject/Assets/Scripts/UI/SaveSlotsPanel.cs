using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Pure presentation for manual/quick save slots. Storage and session changes are handled by the host.
    /// </summary>
    public static class SaveSlotsPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static TextMeshProUGUI Line(Menu080 sc, Transform parent, string value, float x, float y, float width, float height, int px, Color color)
        {
            var label = sc.Put(value, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(width), Mathf.RoundToInt(height), px, color, parent);
            if (label != null)
            {
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.textWrappingMode = TextWrappingModes.NoWrap;
            }
            return label;
        }

        public static void Draw(
            Menu080 sc,
            List<Dictionary<string, object>> rows,
            bool canSave,
            Action<string, int> onAction,
            Action onBack,
            string confirmAction = "",
            int confirmSlot = 0,
            string notice = "")
        {
            if (sc == null || sc.Paper == null) return;
            var panel = MenuStyle071.Surface(sc.Paper, 106, 36, 1068, 648, Hex("#D8E0EAF5"));
            panel.name = "SaveSlotsPanel";
            Line(sc, panel, sc.Tx("ŞİRKET ARŞİVİ", "COMPANY ARCHIVE"), 28, 18, 700, 25, 15, MenuStyle071.Gold);
            Line(sc, panel, sc.Tx("Kayıt yuvaları", "Save slots"), 28, 45, 735, 45, 32, MenuStyle071.Ink);
            sc.Btn("SlotsBack", sc.Tx("Geri", "Back"), onBack, 904, 32, 134, 45, false, panel);
            Line(sc, panel,
                canSave ? sc.Tx("Şirketini kaydet veya kaldığın yerden devam et.", "Save your company or resume a previous session.")
                        : sc.Tx("Devam etmek istediğin şirket kaydını seç.", "Choose a company save to resume."),
                28, 91, 1000, 28, 17, MenuStyle071.Muted);

            for (int i = 0; i < 4; i++)
            {
                int slot = (i + 1) % 4;
                var data = (rows != null && i < rows.Count && rows[i] != null) ? rows[i] : new Dictionary<string, object>();
                string state = data.GetString("status", "empty");
                var card = MenuStyle071.Surface(panel, 24, 127 + i * 111, 1020, 100, slot != 0 ? Hex("#E5EBF2") : Hex("#DCE4EE"));
                card.name = $"Slot{slot}Card";

                string slotLabel = slot != 0 ? string.Format(sc.Tx("Yuva {0}", "Slot {0}"), slot) : sc.Tx("Hızlı kayıt · F5 / F9", "Quick save · F5 / F9");
                Line(sc, card, slotLabel, 16, 9, 264, 28, 19, MenuStyle071.Ink);

                string statusText = state switch
                {
                    "empty" => sc.Tx("Boş", "Empty"),
                    "healthy" => sc.Tx("Kayıtlı", "Saved"),
                    "recoverable" => sc.Tx("Bozuk kayıt · Yedek mevcut", "Corrupt save · Backup available"),
                    "corrupt" => sc.Tx("Bozuk kayıt", "Corrupt save"),
                    _ => "?",
                };
                Line(sc, card, statusText, 286, 10, 300, 26, 15, (state == "recoverable" || state == "corrupt") ? MenuStyle071.Gold : MenuStyle071.Lime);

                if (state == "healthy" || state == "recoverable")
                {
                    Line(sc, card, data.GetString("company", ""), 16, 39, 300, 24, 18, MenuStyle071.Ink);
                    var scenario = StartingScenarios.Entry(data.GetString("scenario", "garage"));
                    var scenLbl = Line(sc, card, DisplayText.L(scenario.GetString("name", "")), 320, 39, 255, 24, 16, MenuStyle071.Gold);
                    if (scenLbl != null) scenLbl.name = $"Slot{slot}Scenario";
                    string stamp = data.GetString("timestamp", "");
                    string details = string.Format(
                        sc.Tx("Gün {0} · Aşama {1} · ${2} · Ekip {3}", "Day {0} · Phase {1} · ${2} · Staff {3}"),
                        data.TryGetValue("day", out var dv) ? dv : "?",
                        data.TryGetValue("phase", out var pv) ? pv : "?",
                        data.TryGetValue("cash", out var cv) ? cv : "?",
                        data.TryGetValue("crew", out var crv) ? crv : "?");
                    Line(sc, card, details + "   |   " + stamp, 16, 68, 566, 24, 15, MenuStyle071.Muted);
                }
                else
                {
                    string hint = state == "empty" ? sc.Tx("Henüz kayıt yok.", "No save yet.") : sc.Tx("Dosya okunamıyor. Bu kayıt yüklenemez.", "Unreadable file. This save cannot be loaded.");
                    Line(sc, card, hint, 16, 46, 560, 30, 16, MenuStyle071.Muted);
                }

                int actionX = 590;
                int capSlot = slot;
                if (confirmSlot == slot && (confirmAction == "save" || confirmAction == "delete"))
                {
                    string prompt = confirmAction == "delete" ? sc.Tx("Bu kayıt silinsin mi?", "Delete this save?") : sc.Tx("Kaydın üzerine yazılsın mı?", "Overwrite this save?");
                    Line(sc, card, prompt, actionX, 6, 395, 28, 17, MenuStyle071.Gold);
                    string capConfirm = confirmAction;
                    sc.Btn($"Slot{slot}Confirm", sc.Tx("Onayla", "Confirm"), () => onAction?.Invoke(capConfirm, capSlot), actionX, 42, 170, 42, true, card);
                    sc.Btn($"Slot{slot}Cancel", sc.Tx("Vazgeç", "Cancel"), () => onAction?.Invoke("cancel", capSlot), actionX + 180, 42, 175, 42, false, card);
                    continue;
                }

                if (canSave)
                {
                    string cmd = slot == 0 ? "quick_save" : (state == "empty" ? "save" : "ask_save");
                    sc.Btn($"Slot{slot}Save", sc.Tx("Kaydet", "Save"), () => onAction?.Invoke(cmd, capSlot), actionX, 32, 118, 42, false, card);
                }
                actionX += 128;

                bool recover = state == "recoverable";
                bool canLoad = state == "healthy" || state == "recoverable";
                string loadCmd = recover ? "recover" : (slot != 0 ? "load" : "quick_load");
                var loadBtn = sc.Btn($"Slot{slot}Load", recover ? sc.Tx("Yedeği yükle", "Load backup") : sc.Tx("Yükle", "Load"), () => onAction?.Invoke(loadCmd, capSlot), actionX, 32, 148, 42, canLoad, card);
                loadBtn.interactable = canLoad;

                if (slot != 0 && state != "empty")
                    sc.Btn($"Slot{slot}Delete", sc.Tx("Sil", "Delete"), () => onAction?.Invoke("ask_delete", capSlot), actionX + 158, 32, 123, 42, false, card);
            }

            Line(sc, panel, !string.IsNullOrEmpty(notice) ? notice : sc.Tx("Manuel yuvalar hızlı kayıttan bağımsızdır.", "Manual slots are separate from quick save."), 28, 594, 1010, 35, 16, MenuStyle071.Muted);
        }
    }
}
