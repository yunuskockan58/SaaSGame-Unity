using System;
using System.Collections.Generic;

namespace SaaSGame.Core.Office
{
    public class HybridDesk
    {
        private static readonly HashSet<string> _hiringRoles = new HashSet<string> { "systems", "dev", "support", "network", "sales" };
        private static bool HiringValidId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (_hiringRoles.Contains(id)) return true;
            var parts = id.Split('_');
            return parts.Length == 2 && _hiringRoles.Contains(parts[0]) && int.TryParse(parts[1], out var n) && n >= 2 && n.ToString() == parts[1];
        }
        public const string OP = "reserve_slot";

        public static string SlotKey(int weekday, string half)
        {
            return $"{weekday}:{half}";
        }

        public static string Window(int day, double minute)
        {
            int weekday = (day - 1) % 7;
            if (weekday >= 5) return "";
            if (minute >= 540.0 && minute < 720.0) return SlotKey(weekday, "am");
            if (minute >= 780.0 && minute < 1080.0) return SlotKey(weekday, "pm");
            return "";
        }

        public static Dictionary<string, object> Bookings(Dictionary<string, object> d, string deskId)
        {
            return d.GetDict("desk_slots").GetDict(deskId);
        }

        public static bool HasSlots(Dictionary<string, object> d, string deskId)
        {
            return d.GetDict("desk_slots").ContainsKey(deskId);
        }

        public static bool Reserved(Dictionary<string, object> d, string deskId)
        {
            return d.GetDict("items").GetDict(deskId).GetString("worker") != "" || HasSlots(d, deskId);
        }

        public static bool ScheduledPerson(Dictionary<string, object> d, string worker)
        {
            if (worker == "") return false;
            foreach (var row in d.GetDict("desk_slots").Values)
            {
                if (row is Dictionary<string, object> rowDict && rowDict.ContainsValue(worker)) return true;
            }
            return false;
        }

        public static string ActiveWorker(Dictionary<string, object> d, string deskId, int day, double minute)
        {
            string dedicated = d.GetDict("items").GetDict(deskId).GetString("worker");
            if (dedicated != "" || !HasSlots(d, deskId)) return dedicated;
            return d.GetDict("desk_slots").GetDict(deskId).GetOrDefault(Window(day, minute), "").ToString();
        }

        public static string StationFor(Dictionary<string, object> d, string worker, int day, double minute)
        {
            if (worker == "") return "";
            foreach (var id in d.GetDict("items").Keys)
            {
                if (d.GetDict("items").GetDict(id).GetString("worker") == worker) return id.ToString();
            }
            string key = Window(day, minute);
            if (key != "")
            {
                foreach (var id in d.GetDict("desk_slots").Keys)
                {
                    if (d.GetDict("desk_slots").GetDict(id).GetOrDefault(key, "").ToString() == worker) return id.ToString();
                }
            }
            return "";
        }

        public static string FulltimeReason(Dictionary<string, object> d, string id, string worker)
        {
            if (HasSlots(d, id)) return "slot_taken";
            return ScheduledPerson(d, worker) ? "person_booked" : "";
        }

        public static string Reason(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            if (a.Count != 5 + (a.ContainsKey("charge") ? 1 : 0)) return "unknown";
            object weekday = a.TryGetValue("weekday", out var wkObj) ? wkObj : -1;
            if (!(weekday is int || weekday is long || weekday is double) || Convert.ToDouble(weekday) < 0 || Convert.ToDouble(weekday) > 4 || Math.Floor(Convert.ToDouble(weekday)) != Convert.ToDouble(weekday)) return "unknown";
            if (a.GetString("half") != "am" && a.GetString("half") != "pm" || !(a["worker"] is string) || !(a["id"] is string)) return "unknown";
            string id = a.GetString("id");
            string who = a.GetString("worker");
            var desk = d.GetDict("items").GetDict(id);
            if (desk.GetString("kind") != "desk") return "needs_desk";
            if (who != "" && !HiringValidId(who)) return "unknown";
            if (desk.GetString("worker") != "") return "slot_taken";
            string key = SlotKey(Convert.ToInt32(weekday), a.GetString("half"));
            var all = d.GetDict("desk_slots");
            string old = all.GetDict(id).GetOrDefault(key, "").ToString();
            if (old == who) return "same";
            if (who == "") return "";
            if (old != "") return "slot_taken";
            foreach (var e in d.GetDict("items").Values)
            {
                if (e.GetString("worker") == who) return "person_booked";
            }
            foreach (var row in all.Values)
            {
                if (row.GetOrDefault(key, "").ToString() == who) return "person_booked";
            }
            return "";
        }

        public static void Mutate(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            string key = SlotKey((int)a.GetOrDefault("weekday", 0), a.GetString("half"));
            if (a.GetString("worker") == "")
            {
                d.GetDict("desk_slots").GetDict(a.GetString("id")).Remove(key);
                if (d.GetDict("desk_slots").GetDict(a.GetString("id")).Count == 0) d.GetDict("desk_slots").Remove(a.GetString("id"));
                if (d.GetDict("desk_slots").Count == 0) d.Remove("desk_slots");
                return;
            }
            if (!d.ContainsKey("desk_slots")) d["desk_slots"] = new Dictionary<string, object>();
            if (!((Dictionary<string, object>)d["desk_slots"]).ContainsKey(a.GetString("id"))) ((Dictionary<string, object>)d["desk_slots"])[a.GetString("id")] = new Dictionary<string, object>();
            ((Dictionary<string, object>)d["desk_slots"]).GetDict(a.GetString("id"))[key] = a.GetString("worker");
        }

        public static void ReplaceDesk(Dictionary<string, object> d, string oldId, string newId)
        {
            if (!HasSlots(d, oldId)) return;
            d["desk_slots"] = d.GetDict("desk_slots");
            d.GetDict("desk_slots")[newId] = d.GetDict("desk_slots").GetDict(oldId);
            d.GetDict("desk_slots").Remove(oldId);
        }

        public static List<Dictionary<string, object>> ReleaseOrders(Dictionary<string, object> d, string who)
        {
            var output = new List<Dictionary<string, object>>();
            var ids = new List<string>(d.GetDict("items").Keys);
            ids.Sort();
            foreach (var id in ids)
            {
                if (d.GetDict("items").GetDict(id).GetString("worker") == who) output.Add(new Dictionary<string, object> { { "op", "assign" }, { "id", id }, { "worker", "" } });
                var slots = Bookings(d, id);
                for (int day = 0; day < 5; day++)
                {
                    foreach (var half in new[] { "am", "pm" })
                    {
                        if (slots.GetOrDefault(SlotKey(day, half), "").ToString() == who)
                        {
                            output.Add(new Dictionary<string, object> { { "op", OP }, { "id", id }, { "weekday", day }, { "half", half }, { "worker", "" } });
                        }
                    }
                }
            }
            return output;
        }

        public static bool ValidPeople(Dictionary<string, object> d, List<Dictionary<string, object>> people)
        {
            var ids = new Dictionary<string, bool>();
            foreach (var person in people)
            {
                if (!person.ContainsKey("id")) continue;
                ids[person.GetString("id")] = true;
            }
            foreach (var a in d.GetList("log"))
            {
                var ad = a as Dictionary<string, object>;
                if (ad.GetString("op") == OP && ad.GetString("worker") != "" && !ids.ContainsKey(ad.GetString("worker"))) return false;
            }
            return true;
        }
    }
}
