using System;
using System.Collections.Generic;
using System.IO;

namespace SaaSGame.Core.Sim
{
    public class SaveSlots
    {
        public static Func<Dictionary<string, object>, string, bool, bool> ChapterLoadInto = null;

        public static string BaseFor(int slot, string root = null)
        {
            if (slot < 0 || slot > 3) return "";
            string leaf = slot == 0 ? "chapter" : $"manual_{slot}_gen_";
            return Path.Combine(root ?? ChapterSave.SaveRoot ?? "", leaf);
        }

        public static Dictionary<string, object> Inspect(int slot, string root = null)
        {
            var result = new Dictionary<string, object>
            {
                ["status"] = "empty",
                ["company"] = "",
                ["day"] = 0,
                ["phase"] = 0,
                ["cash"] = 0,
                ["crew"] = 0,
                ["timestamp"] = "",
            };
            string basePath = BaseFor(slot, root);
            if (string.IsNullOrEmpty(basePath)) return result;

            var best = new Dictionary<string, object>();
            DateTimeOffset modified = DateTimeOffset.MinValue;
            bool corrupt = false;
            for (int i = 0; i < 2; i++)
            {
                string file = basePath + i + ".json";
                if (File.Exists(file + ".tmp")) corrupt = true;
                if (!File.Exists(file)) continue;
                var data = ChapterSave.ReadSlot(basePath, i, slot != 0);
                if (data.IsEmpty())
                {
                    corrupt = true;
                }
                else if (data.GetInt("seq", 0) > best.GetInt("seq", 0))
                {
                    best = data;
                    modified = new DateTimeOffset(File.GetLastWriteTimeUtc(file), TimeSpan.Zero);
                }
            }

            if (best.IsEmpty())
            {
                result["status"] = corrupt ? "corrupt" : "empty";
                return result;
            }

            var state = best.GetDict("state");
            result["status"] = corrupt ? "recoverable" : "healthy";
            result["company"] = state.GetDict("founder").GetString("company", "");
            int fallbackDay = state.GetDict("calendar").GetInt("last_day", state.GetInt("day", 1));
            result["day"] = state.GetDict("office").GetInt("day", fallbackDay);
            result["phase"] = state.GetInt("phase", 0);
            result["scenario"] = state.GetDict("scenario").GetString("id", "garage");
            result["cash"] = state.GetInt("cash", 0);

            int crew = 0;
            foreach (var member in Hiring.Members(
                state.GetList("roster"),
                state.GetBool("role", false),
                state.GetInt("staff", 0) > 0,
                state.GetDict("hr")))
            {
                if (member != null && member.Count > 0) crew += 1;
            }
            result["crew"] = crew;
            result["timestamp"] = modified == DateTimeOffset.MinValue
                ? ""
                : modified.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss") + " UTC";
            return result;
        }

        public static bool SaveSlot(Dictionary<string, object> sim, int slot, string root = null)
        {
            if (slot < 1 || slot > 3) return false;
            return ChapterSave.SaveFrom(sim, BaseFor(slot, root), true);
        }

        public static bool LoadSlot(Dictionary<string, object> sim, int slot, string root = null)
        {
            string basePath = BaseFor(slot, root);
            if (string.IsNullOrEmpty(basePath)) return false;
            if (ChapterLoadInto != null)
                return ChapterLoadInto(sim, basePath, slot != 0);

            var best = new Dictionary<string, object>();
            for (int i = 0; i < 2; i++)
            {
                var data = ChapterSave.ReadSlot(basePath, i, slot != 0);
                if (!data.IsEmpty() && data.GetInt("seq", 0) > best.GetInt("seq", 0))
                    best = data;
            }
            if (best.IsEmpty()) return false;
            var state = best.GetDict("state");
            if (state.IsEmpty()) return false;
            sim.Clear();
            foreach (var kv in state)
                sim[kv.Key] = kv.Value;
            return true;
        }

        public static bool DeleteSlot(int slot, string root = null)
        {
            if (slot < 1 || slot > 3) return false;
            string basePath = BaseFor(slot, root);
            for (int i = 0; i < 2; i++)
            {
                foreach (var suffix in new[] { ".json.tmp", ".json" })
                {
                    string path = basePath + i + suffix;
                    if (!File.Exists(path)) continue;
                    try
                    {
                        File.Delete(path);
                    }
                    catch
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
