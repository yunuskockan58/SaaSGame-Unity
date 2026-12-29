// Temporary bridge until Issue #4-#8 migrates Core/Sim/CloudDatacenter.cs.
// Matches only the exact static signatures called by Core/Office files.
using System;
using System.Collections.Generic;

namespace SaaSGame.Core.Office
{
    public static class CloudDatacenter
    {
        public static Dictionary<string, object> OpenHardware(Dictionary<string, object> d, Dictionary<string, object> sim = null)
            => new Dictionary<string, object>();

        public static double Rate(string kind, int tier)
            => StudioLayout.Rate(kind, tier);

        public static double OfficeClimate(Dictionary<string, object> sim, Dictionary<string, object> openHw)
            => 22.0;

        public static Dictionary<string, object> Row(Dictionary<string, object> sim)
            => new Dictionary<string, object>();

        public static int TechTemperature(Dictionary<string, object> sim, Dictionary<string, object> row)
            => 2200;

        public static double RoomTemperature(Dictionary<string, object> sim, string roomId)
            => 22.0;

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> sim)
            => new Dictionary<string, object>();

        public static Dictionary<string, object> EquipmentReading(Dictionary<string, object> layout, Dictionary<string, object> cloud, Dictionary<string, object> item)
            => new Dictionary<string, object>();

        public static string Location(Dictionary<string, object> layout, Dictionary<string, object> item)
            => "open";
    }
}
