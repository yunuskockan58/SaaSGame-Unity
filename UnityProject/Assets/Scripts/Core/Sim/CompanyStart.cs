using System.Collections.Generic;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    /// <summary>The one way a game begins: the founder, starting cash and an office to fill.</summary>
    public static class CompanyStart
    {
        public const int Cash = 5000;

        public static bool Start(Dictionary<string, object> s, Dictionary<string, object> profile)
        {
            if (profile == null || profile.IsEmpty() || !s.GetDict("founder").IsEmpty()) return false;
            if (s.GetInt("phase", 0) != 0 || s.GetInt("day", 1) != 1) return false;

            s["founder"] = profile.Duplicate(true);
            var studio = StudioLayout.Seed();
            studio["open_floor"] = true;
            s["studio"] = studio;
            s["cash"] = Cash;
            return true;
        }

        public static bool StartEmptyLot(Dictionary<string, object> s, Dictionary<string, object> profile)
        {
            if (!Start(s, profile)) return false;
            s.GetDict("studio")["empty_lot"] = true;
            return true;
        }
    }
}
