using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// Workstation preset bar, accessory builder, area template controls,
    /// station assignment command strip, and live conditions panel.
    /// </summary>
    public class WorkstationMenu
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color ObsGlass = Hex("#E0E7F0EB");
        public static readonly Color ObsBtn = Hex("#E5EBF2");
        public static readonly Color ObsBtnHover = Hex("#EEF3F8");
        public static readonly Color ObsHairline = Hex("#9EB0C4");
        public static readonly Color ObsText = Hex("#1E293B");
        public static readonly Color ObsMuted = Hex("#475569");
        public static readonly Color ObsEmerald = Hex("#14532D");
        public static readonly Color ObsActiveBg = Hex("#36537E");
        public static readonly Color ObsActiveInk = Hex("#F1F5F9");
        public static readonly Color ObsFocus = Hex("#36537E");
        public static readonly string[] Names = { "Starter", "Office", "Enterprise", "Custom" };
        public static readonly string[] Addons = { "monitor", "headset", "lamp", "plant" };

        public int Preset = 0;
        public int Desk = 0;
        public int Pc = 0;
        public Dictionary<string, object> Parts = new Dictionary<string, object>();

        private static void StyleObsButton(Button b, bool selected = false, int px = 13)
        {
            if (b == null) return;
            MenuStyle071.ApplyButtonColors(
                b,
                selected ? ObsActiveBg : ObsBtn,
                selected ? Hex("#416292") : ObsBtnHover,
                selected ? Hex("#2C466C") : Hex("#C9D4E2"),
                Hex("#CBD5E199"),
                selected ? Hex("#273E61") : ObsHairline,
                selected ? ObsActiveInk : ObsText,
                Hex("#64748B"),
                px,
                true);
        }

        public int Cost(int index = 3)
        {
            int result = StudioLayout.Price("desk", index == 3 ? Desk : index) + StudioLayout.Price("pc", index == 3 ? Pc : index);
            if (index == 3)
            {
                foreach (var kv in Parts)
                    result += StudioLayout.Price(kv.Key, Convert.ToInt32(kv.Value));
            }
            return result;
        }

        public void Choose(Menu080 sc, int index)
        {
            Preset = index;
            if (index < 3)
            {
                Parts = new Dictionary<string, object>();
                Desk = index;
                Pc = index;
            }
            if (sc.Tool == "station")
            {
                sc.ClearDesign();
                sc.StudioNote = "";
                sc.Refresh();
            }
            else
            {
                sc.ChooseTool("station");
            }
        }

        public void Cycle(Menu080 sc, string part)
        {
            if (part == "desk") Desk = (Desk + 1) % 3;
            else Pc = (Pc + 1) % 3;
            Choose(sc, 3);
        }

        public void CopyStation(Menu080 sc, string id)
        {
            var data = sc.Data();
            Parts = StudioLayout.Parts(data, id).Duplicate(true);
            Parts.Remove("chair");
            Desk = data.GetDict("items").GetDict(id).GetInt("tier", 0);
            Pc = StudioLayout.Computer(data, id).GetInt("tier", 0);
            Choose(sc, 3);
        }

        public void Draw(Menu080 sc, Transform tools, int rowY = 6, int pillY = -1)
        {
            for (int i = 0; i < 3; i++)
            {
                bool sel = sc.Tool == "station" && Preset == i;
                int capI = i;
                var b = sc.Btn($"Preset{i}", $"{Names[i]} · ${Cost(i)}", () => Choose(sc, capI), 10 + i * 186, rowY, 178, 36, false, tools);
                MenuStyle071.ActionBtn(b, 178, 36, sel, 13, "soft");
                StyleObsButton(b, sel, 12);
            }
            if (pillY >= 0 && sc.Tool == "station")
            {
                string[] desks = { sc.Tx("Ahşap", "Wood"), sc.Tx("Beyaz", "White"), sc.Tx("Grafit", "Graphite") };
                string[] pcs = { sc.Tx("Tek ekran", "Single"), sc.Tx("Geniş ekran", "Wide"), sc.Tx("Çift ekran", "Dual") };
                var deskBtn = sc.Btn("CycleDesk", $"{desks[Desk]} ${StudioLayout.Price("desk", Desk)}", () => Cycle(sc, "desk"), 10, pillY, 168, 30, false, tools);
                var pcBtn = sc.Btn("CyclePC", $"{pcs[Pc]} ${StudioLayout.Price("pc", Pc)}", () => Cycle(sc, "pc"), 184, pillY, 178, 30, false, tools);
                MenuStyle071.ActionBtn(deskBtn, 168, 30, false, 12, "soft", "desk");
                MenuStyle071.ActionBtn(pcBtn, 178, 30, false, 12, "soft", "pc");
                StyleObsButton(deskBtn, false, 12);
                StyleObsButton(pcBtn, false, 12);
            }
        }

        public void Assign(Menu080 sc, string id, string worker)
        {
            var action = new Dictionary<string, object> { ["op"] = "assign", ["id"] = id, ["worker"] = worker };
            string why = HybridPlanner.ActionReason(sc, action);
            if (string.IsNullOrEmpty(why) && sc.Sim.StudioAction(action))
                sc.StudioNote = sc.Tx("Atama güncellendi", "Assignment updated");
            else
                sc.StudioNote = HybridPlanner.ReasonText(sc, why);
            sc.Refresh();
        }

        public void Selection(Menu080 sc)
        {
            var d = sc.Data();
            var items = d.GetDict("items");
            if (string.IsNullOrEmpty(sc.SelectedItem) || !items.ContainsKey(sc.SelectedItem)) return;
            var item = items.GetDict(sc.SelectedItem);
            string id = StudioLayout.MountedKind(item.GetString("kind", "")) ? item.GetString("desk", sc.SelectedItem) : sc.SelectedItem;
            if (items.GetDict(id).GetString("kind", "") != "desk") return;

            ConditionsPanel(sc, id);
            if (StudioLayout.Computer(d, id).Count == 0) return;

            var bar = MenuStyle071.Island(sc.Paper, 22, 435, 1236, 105, ObsGlass);
            MenuStyle071.ApplyBoxBorder(bar.gameObject, ObsHairline, true);
            bar.name = "StationCommands";

            bool mounted = StudioLayout.MountedKind(item.GetString("kind", ""));
            foreach (var kv in items)
            {
                if (kv.Value is Dictionary<string, object> it && it.GetString("kind", "") == "pc" && it.GetString("desk", "") == id)
                {
                    string component = mounted ? id : kv.Key;
                    string caption = mounted ? sc.Tx("İstasyonu seç", "Select station") : sc.Tx("Yalnız PC", "PC only");
                    sc.Btn("SelectComponent", caption, () => SelectPart(sc, component), 494, 9, 463, 40, false, bar);
                    break;
                }
            }

            string worker = items.GetDict(id).GetString("worker", "");
            sc.Btn("StationUpgrade", sc.Tx("Donanımı yükselt", "Upgrade hardware"), () => sc.ManagementMenu.OpenUpgrade(sc, id, worker), 967, 9, 256, 40, false, bar);

            // Template name input
            var entryBox = UiHelpers.CreatePanel("TemplateName", bar, Hex("#CDD7E3"));
            MenuStyle071.ApplyBoxBorder(entryBox.gameObject, ObsHairline, false);
            MenuStyle071.Place(entryBox, 12, 9, 257, 40);
            var area = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            area.SetParent(entryBox, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(10, 4);
            area.offsetMax = new Vector2(-10, -4);
            var txt = UiHelpers.CreateLabel("Text", area, "", 14);
            txt.color = ObsText;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            var entry = entryBox.gameObject.AddComponent<TMP_InputField>();
            entry.textViewport = area;
            entry.textComponent = txt;
            entry.characterLimit = 32;

            void SaveTemplate()
            {
                string tname = entry.text.Trim();
                var act = new Dictionary<string, object> { ["op"] = "template_save", ["id"] = id, ["name"] = tname, ["unified"] = true };
                string reason = sc.Sim.StudioReason(act);
                if (!string.IsNullOrEmpty(reason) || !sc.Sim.StudioAction(act))
                {
                    sc.StudioNote = sc.TextReason(reason);
                    sc.UpdateStudioContext();
                    return;
                }
                sc.StudioNote = sc.Tx("Şablon kaydedildi: ", "Template saved: ") + tname;
                sc.Refresh();
            }
            sc.Btn("SaveTemplate", sc.Tx("Şablonu kaydet", "Save template"), SaveTemplate, 279, 9, 205, 40, false, bar);
            entry.onSubmit.AddListener(_ => SaveTemplate());

            string hint = HrUi.MentorHint(sc, id);
            if (!string.IsNullOrEmpty(hint))
            {
                var strip = MenuStyle071.Surface(bar, 810, 55, 413, 40, Hex("#CBE3D4"));
                MenuStyle071.ApplyBoxBorder(strip.gameObject, Hex("#96C2A7"), false);
                sc.ManagementMenu.BoardLine(sc, strip, "BuildMentorHint", hint, 12, 8, 389, 25, 14, Hex("#14532D"));
            }

            // Employee dropdown
            var ids = new List<string> { "" };
            var labels = new List<string> { sc.Tx("Personel seç", "Choose employee") };
            int selIdx = 0;
            foreach (var e in sc.Sim.Employees())
            {
                if (e == null || e.Count == 0) continue;
                string eid = e.GetString("id", "");
                ids.Add(eid);
                labels.Add($"{e.GetString("name", "")}  ·  {HrUi.Role(sc, e.GetString("role", ""))}");
                if (eid == worker) selIdx = ids.Count - 1;
            }
            var ddBox = UiHelpers.CreatePanel("EmployeePicker", bar, ObsBtn);
            MenuStyle071.ApplyBoxBorder(ddBox.gameObject, ObsHairline, true);
            MenuStyle071.Place(ddBox, 12, 55, 257, 40);
            var ddLbl = UiHelpers.CreateLabel("Label", ddBox, labels[selIdx], 13);
            ddLbl.color = ObsText;
            ddLbl.overflowMode = TextOverflowModes.Ellipsis;
            ddLbl.alignment = TextAlignmentOptions.MidlineLeft;
            ddLbl.rectTransform.anchorMin = Vector2.zero;
            ddLbl.rectTransform.anchorMax = Vector2.one;
            ddLbl.rectTransform.offsetMin = new Vector2(8, 0);
            ddLbl.rectTransform.offsetMax = new Vector2(-20, 0);
            var picker = ddBox.gameObject.AddComponent<TMP_Dropdown>();
            picker.captionText = ddLbl;
            for (int i = 0; i < labels.Count; i++) picker.options.Add(new TMP_Dropdown.OptionData(labels[i]));
            picker.SetValueWithoutNotify(selIdx);

            var assignBtn = sc.Btn("AssignWorker", sc.Tx("Tam ata", "Full-time"), () =>
            {
                if (picker.value > 0 && picker.value < ids.Count) Assign(sc, id, ids[picker.value]);
            }, 279, 55, 125, 40, true, bar);
            assignBtn.interactable = ids.Count > 1;
            StyleObsButton(assignBtn, true, 13);

            var unassignBtn = sc.Btn("Unassign", sc.Tx("Atamayı kaldır", "Unassign"), () => Assign(sc, id, ""), 414, 55, 181, 40, false, bar);
            unassignBtn.interactable = !string.IsNullOrEmpty(worker);
            StyleObsButton(unassignBtn, false, 13);

            var extras = StudioLayout.Parts(d, id).Duplicate(true);
            extras.Remove("chair");
            int quote = StudioLayout.Price("desk", items.GetDict(id).GetInt("tier", 0)) + StudioLayout.Price("pc", StudioLayout.Computer(d, id).GetInt("tier", 0));
            foreach (var kv in extras) quote += StudioLayout.Price(kv.Key, Convert.ToInt32(kv.Value));
            var copyBtn = sc.Btn("CopyStation", $"{sc.Tx("Kopyala", "Copy")}   ${quote}", () => CopyStation(sc, id), 605, 55, 195, 40, false, bar);
            StyleObsButton(copyBtn, false, 13);
        }

        public void SelectPart(Menu080 sc, string id)
        {
            sc.ClearDesign();
            sc.SelectedItem = id;
            sc.Refresh();
        }

        public void ConditionsPanel(Menu080 sc, string id)
        {
            var m = WorkstationConditions.Measure(sc.Sim.State, id);
            bool meetingAccess = m.GetBool("meeting_access", false);
            var panel = MenuStyle071.Island(sc.Paper, 902, meetingAccess ? 97 : 125, 353, meetingAccess ? 320 : 292, ObsGlass);
            MenuStyle071.ApplyBoxBorder(panel.gameObject, ObsHairline, true);
            panel.name = "StationConditions";

            sc.Put(sc.Tx("İSTASYON KOŞULLARI", "WORKSTATION CONDITIONS"), 14, 9, 324, 22, 12, ObsText, panel);
            var sep = UiHelpers.CreatePanel("Sep", panel, ObsHairline);
            sep.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(sep, 14, 34, 325, 1);

            int deskTier = sc.Data().GetDict("items").GetDict(id).GetInt("tier", 0) + 1;
            var rows = new (string Label, string Value)[]
            {
                (sc.Tx("Masa konforu", "Desk comfort"), $"×{m.GetDouble("desk_comfort", 1.0):F2}"),
                (sc.Tx("Masa + sandalye", "Desk + chair"), string.Format(DisplayText.L("Seviye %d").Replace("%d", "{0}"), deskTier)),
                (sc.Tx("PC işlem hızı", "PC speed"), $"×{m.GetDouble("pc_speed", 1.0):F2}"),
                (sc.Tx("Monitör odağı", "Monitor focus"), $"×{m.GetDouble("monitor_focus", 1.0):F2}"),
                (sc.Tx("Gürültü maruziyeti", "Noise exposure"), $"{Mathf.RoundToInt(100f * (float)m.GetDouble("noise", 0.0))}%"),
                (sc.Tx("İklim", "Climate"), $"{m.GetDouble("climate", 22.0):F1} °C"),
                (sc.Tx("Kahveye erişim", "Coffee access"), m.GetBool("coffee_access", false) ? sc.Tx("Var", "Yes") : sc.Tx("Yok", "No")),
                (sc.Tx("Bitki ve aydınlatma", "Plants and light"), $"×{m.GetDouble("plant_lighting", 1.0):F2}"),
            };
            for (int n = 0; n < rows.Length; n++)
            {
                sc.Put(rows[n].Label, 15, 40 + 25 * n, 217, 24, 14, ObsMuted, panel);
                var val = sc.Put(rows[n].Value, 232, 40 + 25 * n, 101, 24, 14, ObsText, panel);
                val.alignment = TextAlignmentOptions.Right;
            }

            var footSep = UiHelpers.CreatePanel("FootSep", panel, ObsHairline);
            footSep.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(footSep, 14, 244, 325, 1);
            sc.Put(string.Format(sc.Tx("Net hız ×{0:F2}   ·   Mola ihtiyacı ×{1:F2}", "Net speed ×{0:F2}   ·   Break need ×{1:F2}"),
                m.GetDouble("net_speed", 1.0), m.GetDouble("need_rate", 1.0)), 15, 249, 325, 29, 14, ObsEmerald, panel);

            if (meetingAccess)
                sc.Put(QuickInspector.MeetingLine(sc, true), 15, 282, 324, 24, 13, ObsText, panel);
        }

        public void ChooseAccessory(Menu080 sc, string kind) => sc.ChooseTool(kind);

        public void Accessories(Menu080 sc, Transform tools, int pillY = 6)
        {
            var partKinds = new (string Kind, string Id, string Label)[]
            {
                ("desk", "Tooldesk", sc.Tx("Masa", "Desk")),
                ("pc", "Toolpc", sc.Tx("PC", "PC")),
                ("monitor", "Partmonitor", sc.Tx("Monitör", "Monitor")),
                ("headset", "Partheadset", sc.Tx("Kulaklık", "Headset")),
            };
            for (int i = 0; i < partKinds.Length; i++)
            {
                var pk = partKinds[i];
                bool sel = sc.Tool == pk.Kind;
                string capKind = pk.Kind;
                var b = sc.Btn(pk.Id, $"{pk.Label} · ${StudioLayout.Price(pk.Kind, 0)}", () => ChooseAccessory(sc, capKind), 10 + i * 154, pillY, 148, 36, false, tools);
                MenuStyle071.ActionBtn(b, 148, 36, sel, 12, "soft");
                StyleObsButton(b, sel, 12);
            }
        }

        public void AreaControls(Menu080 sc, Transform tools, int pillY = 6)
        {
            var templatesDict = sc.Data().GetDict("templates");
            if (sc.Sim.Employees().Count == 0 && templatesDict.Count == 0) return;

            bool areaMode = sc.Tool == "area";
            var names = new List<string>(templatesDict.Keys);
            names.Sort(StringComparer.Ordinal);
            var keys = new List<string> { "" };
            var labels = new List<string> { sc.Tx("Mevcut istasyon", "Current setup") };
            int selIdx = 0;
            foreach (var key in names)
            {
                keys.Add(key);
                labels.Add(key);
                if (areaMode && sc.AreaName == key) selIdx = keys.Count - 1;
            }

            var ddBox = UiHelpers.CreatePanel("TemplatePicker", tools, ObsBtn);
            MenuStyle071.ApplyBoxBorder(ddBox.gameObject, ObsHairline, true);
            MenuStyle071.Place(ddBox, 374, pillY, 176, 30);
            var ddLbl = UiHelpers.CreateLabel("Label", ddBox, labels[selIdx], 12);
            ddLbl.color = ObsText;
            ddLbl.overflowMode = TextOverflowModes.Ellipsis;
            ddLbl.alignment = TextAlignmentOptions.MidlineLeft;
            ddLbl.rectTransform.anchorMin = Vector2.zero;
            ddLbl.rectTransform.anchorMax = Vector2.one;
            ddLbl.rectTransform.offsetMin = new Vector2(6, 0);
            ddLbl.rectTransform.offsetMax = new Vector2(-18, 0);
            var picker = ddBox.gameObject.AddComponent<TMP_Dropdown>();
            picker.captionText = ddLbl;
            for (int i = 0; i < labels.Count; i++) picker.options.Add(new TMP_Dropdown.OptionData(labels[i]));
            picker.SetValueWithoutNotify(selIdx);

            var area = sc.Btn("AreaDraw", sc.Tx("Alan çiz", "Draw area"), () => sc.BeginArea(keys[Mathf.Clamp(picker.value, 0, keys.Count - 1)]), 556, pillY, 106, 30, false, tools);
            StyleObsButton(area, areaMode, 12);

            var del = sc.Btn("DeleteTemplate", sc.Tx("Şablonu sil", "Delete template"), () =>
            {
                string key = keys[Mathf.Clamp(picker.value, 0, keys.Count - 1)];
                if (string.IsNullOrEmpty(key) || !sc.Sim.StudioAction(new Dictionary<string, object> { ["op"] = "template_delete", ["name"] = key })) return;
                sc.AreaName = "";
                sc.ChooseTool("station");
            }, 668, pillY, 118, 30, false, tools);
            StyleObsButton(del, false, 12);
            del.interactable = picker.value > 0;

            picker.onValueChanged.AddListener(i =>
            {
                if (areaMode || i > 0) sc.BeginArea(keys[i]);
                else del.interactable = false;
            });
        }
    }
}
