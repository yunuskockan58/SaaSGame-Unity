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
    /// Weekly hybrid / full-time workstation scheduler.
    /// Pending UI choices never write to the ledger until confirmed.
    /// </summary>
    public class HybridPlanner
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;
        public static readonly Color Teal = Hex("#36537E");

        public string DeskId = "";
        public string PersonId = "";
        public int Weekday = 0;
        public string Half = "am";
        public bool Shared = true;
        public string Note = "";
        public bool NoteBad = false;

        public static string[] Days(Menu080 sc) => new[]
        {
            sc.Tx("Pzt", "Mon"), sc.Tx("Sal", "Tue"), sc.Tx("Çar", "Wed"), sc.Tx("Per", "Thu"), sc.Tx("Cum", "Fri"),
        };

        public static string DeskName(Menu080 sc, string id)
        {
            string trimmed = (id ?? "").StartsWith("i", StringComparison.Ordinal) ? id.Substring(1) : (id ?? "");
            return sc.Tx("İstasyon ", "Station ") + trimmed.ToUpperInvariant();
        }

        public static string Person(Menu080 sc, string id)
        {
            foreach (var e in sc.Sim.Employees())
            {
                if (e != null && e.Count > 0 && e.GetString("id", "") == id)
                    return e.GetString("name", id);
            }
            return string.IsNullOrEmpty(id) ? sc.Tx("Boş", "Free") : id;
        }

        public static string FirstDesk(Menu080 sc, string worker)
        {
            var data = sc.Data();
            if (!string.IsNullOrEmpty(worker))
            {
                var off = sc.Sim.State.GetDict("office");
                string active = HybridDesk.StationFor(data, worker, off.GetInt("day", 1), off.GetDouble("minute", 540));
                if (!string.IsNullOrEmpty(active)) return active;
                foreach (var kv in data.GetDict("desk_slots"))
                {
                    if (kv.Value is Dictionary<string, object> slots)
                    {
                        foreach (var sv in slots.Values)
                        {
                            if (sv?.ToString() == worker) return kv.Key;
                        }
                    }
                }
            }
            foreach (var kv in data.GetDict("items"))
            {
                if (kv.Value is Dictionary<string, object> item && item.GetString("kind", "") == "desk" && StudioLayout.Computer(data, kv.Key).Count > 0)
                    return kv.Key;
            }
            return "";
        }

        public static string Schedule(Menu080 sc, string id)
        {
            var d = sc.Data();
            foreach (var kv in d.GetDict("items"))
            {
                if (kv.Value is Dictionary<string, object> item && item.GetString("worker", "") == id)
                    return sc.Tx("Tam zamanlı", "Full-time") + "  ·  " + DeskName(sc, kv.Key);
            }
            var pieces = new List<string>();
            var dayLabels = Days(sc);
            foreach (var kv in d.GetDict("desk_slots"))
            {
                var row = HybridDesk.Bookings(d, kv.Key);
                var chunks = new List<string>();
                for (int i = 0; i < 5; i++)
                {
                    var periods = new List<string>();
                    if (row.GetString(HybridDesk.SlotKey(i, "am"), "") == id) periods.Add(sc.Tx("ÖÖ", "AM"));
                    if (row.GetString(HybridDesk.SlotKey(i, "pm"), "") == id) periods.Add(sc.Tx("ÖS", "PM"));
                    if (periods.Count > 0) chunks.Add($"{dayLabels[i]} {string.Join("/", periods)}");
                }
                if (chunks.Count > 0) pieces.Add($"{DeskName(sc, kv.Key)}: {string.Join(", ", chunks)}");
            }
            if (pieces.Count == 0) return sc.Tx("Atama yok", "Not assigned");
            return sc.Tx("Hibrit", "Shared") + "  ·  " + string.Join("  /  ", pieces);
        }

        public void Open(Menu080 sc, string desk, string worker)
        {
            var data = sc.Data();
            var items = data.GetDict("items");
            DeskId = (!string.IsNullOrEmpty(desk) && items.GetDict(desk).GetString("kind", "") == "desk") ? desk : FirstDesk(sc, worker);
            string owner = items.GetDict(DeskId).GetString("worker", "");
            PersonId = !string.IsNullOrEmpty(worker) ? worker : owner;
            Shared = string.IsNullOrEmpty(owner);
            var off = sc.Sim.State.GetDict("office");
            int mod = (off.GetInt("day", 1) - 1) % 7;
            if (mod < 0) mod += 7;
            Weekday = Mathf.Clamp(mod, 0, 4);
            Half = off.GetDouble("minute", 540) >= 780 ? "pm" : "am";
            Note = "";
        }

        public void SetMode(Menu080 sc, bool v) { Shared = v; Note = ""; sc.Refresh(); }
        public void SelectSlot(Menu080 sc, int i, string h) { Weekday = i; Half = h; Note = ""; sc.Refresh(); }

        public Dictionary<string, object> Action(string worker)
        {
            if (Shared)
                return new Dictionary<string, object> { ["op"] = HybridDesk.OP, ["id"] = DeskId, ["weekday"] = Weekday, ["half"] = Half, ["worker"] = worker };
            return new Dictionary<string, object> { ["op"] = "assign", ["id"] = DeskId, ["worker"] = worker };
        }

        public static string ReasonText(Menu080 sc, string r) => r switch
        {
            "slot_taken" => sc.Tx("İstasyon başka birine ayrılmış. Önce mevcut atamayı kaldır.", "This station is reserved. Clear its current assignment first."),
            "person_booked" => sc.Tx("Çalışan bu saatte başka bir istasyona atanmış. Önce o atamayı kaldır.", "This employee is booked elsewhere at this time. Clear that assignment first."),
            "founder_in_use" => sc.Tx("Kurucu bu istasyonu kullanıyor. Başka bir masa veya zaman dilimi seç.", "The founder is using this station. Choose a different desk or time slot."),
            "hybrid_window" => sc.Tx("Bu dönemde saatlik ofis takvimi kapalı; yalnızca önceki atamaları kaldırabilirsin.", "The office clock is inactive in this period. You can clear existing bookings."),
            "same" => sc.Tx("Bu atama zaten kayıtlı.", "This assignment is already saved."),
            "no_worker" or "employee" or "not_hired" => sc.Tx("Önce ekipten bir çalışan seç.", "Choose a hired employee first."),
            _ => sc.TextReason(r),
        };

        public static string ActionReason(Menu080 sc, Dictionary<string, object> req)
        {
            string canonical = sc.Sim.StudioReason(req);
            string worker = req.GetString("worker", "");
            if (!string.IsNullOrEmpty(canonical) || string.IsNullOrEmpty(worker)) return canonical;
            if (sc.FounderUsingDesk(req.GetString("id", "")))
            {
                var off = sc.Sim.State.GetDict("office");
                string at = HybridDesk.Window(off.GetInt("day", 1), off.GetDouble("minute", 540));
                if (req.GetString("op", "") == "assign" || HybridDesk.SlotKey(req.GetInt("weekday", 0), req.GetString("half", "am")) == at)
                    return "founder_in_use";
            }
            return "";
        }

        public void Commit(Menu080 sc, bool remove)
        {
            var req = Action(remove ? "" : PersonId);
            string r = ActionReason(sc, req);
            if (string.IsNullOrEmpty(r) && sc.Sim.StudioAction(req))
            {
                Note = remove ? sc.Tx("Atama kaldırıldı.", "Assignment cleared.") : sc.Tx("Atama kaydedildi.", "Assignment saved.");
                NoteBad = false;
            }
            else
            {
                Note = !string.IsNullOrEmpty(r) ? ReasonText(sc, r) : sc.Tx("Atama değişti. Takvimi tekrar kontrol et.", "Assignment changed. Check the calendar again.");
                NoteBad = true;
            }
            sc.Refresh();
        }

        private TMP_Dropdown Picker(Menu080 sc, Transform p, string id, float x, float y, float w, List<(string Id, string Label)> values, string selected, bool station)
        {
            var box = UiHelpers.CreatePanel(id, p, MenuStyle071.GlassSoft);
            MenuStyle071.ApplyBoxBorder(box.gameObject, MenuStyle071.Border, true);
            MenuStyle071.Place(box, x, y, w, 42);

            string shown = values.Count == 0 ? sc.Tx("Henüz çalışan yok", "No employees yet") : values[0].Label;
            int selectedIdx = 0;
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i].Id == selected) { selectedIdx = i; shown = values[i].Label; break; }
            }

            var lbl = UiHelpers.CreateLabel("Label", box, shown, 14);
            lbl.color = MenuStyle071.Ink;
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            lbl.rectTransform.anchorMin = Vector2.zero;
            lbl.rectTransform.anchorMax = Vector2.one;
            lbl.rectTransform.offsetMin = new Vector2(10, 0);
            lbl.rectTransform.offsetMax = new Vector2(-24, 0);

            var dd = box.gameObject.AddComponent<TMP_Dropdown>();
            dd.captionText = lbl;
            dd.options.Clear();
            if (values.Count == 0)
            {
                dd.options.Add(new TMP_Dropdown.OptionData(shown));
                dd.interactable = false;
            }
            else
            {
                for (int i = 0; i < values.Count; i++)
                    dd.options.Add(new TMP_Dropdown.OptionData(values[i].Label));
                dd.SetValueWithoutNotify(selectedIdx);
                dd.onValueChanged.AddListener(idx =>
                {
                    if (idx < 0 || idx >= values.Count) return;
                    if (station) DeskId = values[idx].Id;
                    else PersonId = values[idx].Id;
                    Note = "";
                    sc.Refresh();
                });
            }
            dd.RefreshShownValue();
            return dd;
        }

        public void Draw(Menu080 sc, Transform parent, Action back)
        {
            var box = MenuStyle071.Surface(parent, 28, 73, 884, 469, Hex("#183039ee"));
            box.name = "HybridPlanner";

            var data = sc.Data();
            var items = data.GetDict("items");
            var desks = new List<(string Id, string Label)>();
            foreach (var kv in items)
            {
                if (kv.Value is Dictionary<string, object> item && item.GetString("kind", "") == "desk" && StudioLayout.Computer(data, kv.Key).Count > 0)
                    desks.Add((kv.Key, DeskName(sc, kv.Key)));
            }

            if (desks.Count == 0)
            {
                sc.Put(sc.Tx("Henüz kullanılabilir istasyon yok.", "No workstation is ready yet."), 20, 80, 840, 45, 24, MenuStyle071.Ink, box);
                sc.Put(sc.Tx("Ofise masa ve PC yerleştirdikten sonra haftalık planı hazırlayabilirsin.", "Place a desk and PC in the office to start scheduling."), 20, 134, 840, 45, 18, MenuStyle071.Muted, box);
                sc.Btn("HybridBack", sc.Tx("Ekibime dön", "Back to team"), back, 20, 390, 220, 45, false, box);
                return;
            }

            if (string.IsNullOrEmpty(DeskId) || !desks.Exists(x => x.Id == DeskId))
                DeskId = desks[0].Id;

            var workers = new List<(string Id, string Label)>();
            foreach (var e in sc.Sim.Employees())
            {
                if (e != null && e.Count > 0)
                    workers.Add((e.GetString("id", ""), e.GetString("name", "")));
            }
            if (workers.Count > 0 && !workers.Exists(x => x.Id == PersonId))
                PersonId = workers[0].Id;

            sc.Put(sc.Tx("HAFTALIK İSTASYON PLANI", "WEEKLY STATION PLAN"), 18, 9, 650, 28, 16, Teal, box);
            sc.Btn("HybridBack", sc.Tx("Ekibime dön", "Back to team"), back, 685, 10, 180, 40, false, box);
            sc.Put(sc.Tx("İstasyon", "Station"), 18, 48, 270, 24, 15, MenuStyle071.Muted, box);
            sc.Put(sc.Tx("Çalışan", "Employee"), 320, 48, 280, 24, 15, MenuStyle071.Muted, box);

            Picker(sc, box, "HybridDesk", 18, 73, 287, desks, DeskId, true);
            Picker(sc, box, "HybridWorker", 320, 73, 301, workers, PersonId, false);

            sc.Btn("HybridModeShared", sc.Tx("Hibrit plan", "Shared schedule"), () => SetMode(sc, true), 18, 128, 233, 42, Shared, box);
            sc.Btn("HybridModeFull", sc.Tx("Tam zamanlı", "Full-time"), () => SetMode(sc, false), 261, 128, 233, 42, !Shared, box);

            string owner = items.GetDict(DeskId).GetString("worker", "");
            var row = HybridDesk.Bookings(data, DeskId);
            string context = !string.IsNullOrEmpty(owner)
                ? sc.Tx("Tam zamanlı: ", "Full-time: ") + Person(sc, owner)
                : string.Format(sc.Tx("Haftada {0} / 10 dilim ayrılmış", "{0} / 10 weekly slots booked"), row.Count);
            sc.Put(context, 514, 131, 349, 39, 16, Teal, box).name = "HybridSummary";

            string reservedBy = owner;
            var dayLabels = Days(sc);
            if (Shared)
            {
                reservedBy = row.GetString(HybridDesk.SlotKey(Weekday, Half), "");
                sc.Put(sc.Tx("Her hafta tekrar eder. Öğle arası 12:00–13:00 serbesttir.", "Repeats weekly. Lunch (12:00–13:00) is unbooked."), 18, 178, 843, 27, 16, MenuStyle071.Muted, box);
                for (int i = 0; i < 5; i++)
                {
                    int x = 123 + i * 148;
                    sc.Put(dayLabels[i], x, 209, 143, 25, 16, Teal, box);
                    for (int j = 0; j < 2; j++)
                    {
                        string h = j == 0 ? "am" : "pm";
                        string who = !string.IsNullOrEmpty(owner) ? owner : row.GetString(HybridDesk.SlotKey(i, h), "");
                        string lbl = Person(sc, who);
                        int capI = i;
                        string capH = h;
                        var b = sc.Btn($"HybridSlot_{i}_{h}", lbl, () => SelectSlot(sc, capI, capH), x, 238 + 49 * j, 141, 43, i == Weekday && h == Half, box);
                        var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
                        if (tmp != null) tmp.overflowMode = TextOverflowModes.Ellipsis;
                    }
                }
                sc.Put("09:00–12:00", 17, 239, 108, 42, 15, MenuStyle071.Muted, box);
                sc.Put("13:00–18:00", 17, 288, 108, 42, 15, MenuStyle071.Muted, box);
            }
            else
            {
                sc.Put(sc.Tx("İstasyonu tek bir çalışana ayır.", "Reserve this workstation for one employee."), 18, 202, 840, 40, 22, MenuStyle071.Ink, box);
                string details = sc.Tx("Hibrit kullanıma geçmek için önce tam zamanlı atamayı kaldır.", "Before sharing a dedicated station, clear its full-time assignment.");
                if (row.Count > 0)
                    details = sc.Tx("Bu masada hibrit atamalar var. Tam zamanlı atama için önce bu dilimleri boşalt.", "This station has shared bookings. Clear those slots before assigning full-time.");
                else if (string.IsNullOrEmpty(owner))
                    details = sc.Tx("Tam zamanlı atama yapıldığında bu istasyona hibrit randevu verilemez.", "A full-time assignment keeps all shared slots unavailable.");

                if (!string.IsNullOrEmpty(PersonId) && owner != PersonId && row.Count == 0)
                {
                    foreach (var kv in items)
                    {
                        if (kv.Key != DeskId && kv.Value is Dictionary<string, object> it && it.GetString("worker", "") == PersonId)
                        {
                            details = string.Format(sc.Tx("{0} ataması bu masaya taşınacak.", "The assignment at {0} will move to this desk."), DeskName(sc, kv.Key));
                            break;
                        }
                    }
                }
                var detLbl = sc.Put(details, 18, 254, 840, 59, 17, MenuStyle071.Muted, box);
                detLbl.textWrappingMode = TextWrappingModes.Normal;
            }

            string why = !string.IsNullOrEmpty(PersonId) ? ActionReason(sc, Action(PersonId)) : "no_worker";
            string clearReason = sc.Sim.StudioReason(Action(""));
            string selectedSlot = Shared ? $"{dayLabels[Weekday]} {(Half == "am" ? "09:00–12:00" : "13:00–18:00")}" : sc.Tx("Tam zamanlı", "Full-time");
            string advice = $"{selectedSlot}  ·  {Person(sc, reservedBy)}";
            string feedback = !string.IsNullOrEmpty(Note) ? Note : (!string.IsNullOrEmpty(why) ? ReasonText(sc, why) : sc.Tx("Kaydetmek için atamayı onayla.", "Confirm to save this assignment."));
            Color fbCol = (!string.IsNullOrEmpty(Note) ? NoteBad : (!string.IsNullOrEmpty(why) && why != "same")) ? MenuStyle071.Gold : MenuStyle071.Ink;
            var fbLbl = sc.Put(advice + "\n" + feedback, 18, 339, 847, 68, 16, fbCol, box);
            fbLbl.name = "HybridFeedback";
            fbLbl.textWrappingMode = TextWrappingModes.Normal;

            bool canClear = !string.IsNullOrEmpty(reservedBy) && string.IsNullOrEmpty(clearReason);
            var clearBtn = sc.Btn(Shared ? "HybridClear" : "HybridUnassign", sc.Tx("Atamayı kaldır", "Clear assignment"), () => Commit(sc, true), 18, 411, 273, 44, false, box);
            clearBtn.interactable = canClear;
            var saveBtn = sc.Btn(Shared ? "HybridSave" : "HybridAssign", Shared ? sc.Tx("Dilimi kaydet", "Save slot") : sc.Tx("Tam zamanlı ata", "Assign full-time"), () => Commit(sc, false), 303, 411, 300, 44, true, box);
            saveBtn.interactable = string.IsNullOrEmpty(why);
        }
    }
}
