// Temporary forwarding bridge so Core/Office callers remain unchanged until Kapı 2 cleanup.
// Delegates directly to SaaSGame.Core.Sim.CloudDatacenter.
using System.Collections.Generic;

namespace SaaSGame.Core.Office
{
    public static class CloudDatacenter
    {
        public static Dictionary<string, object> OpenHardware(Dictionary<string, object> d, Dictionary<string, object> sim = null)
            => SaaSGame.Core.Sim.CloudDatacenter.OpenHardware(d, sim);

        public static double Rate(string kind, int tier)
            => SaaSGame.Core.Sim.CloudDatacenter.Rate(kind, tier);

        public static double OfficeClimate(Dictionary<string, object> sim, Dictionary<string, object> openHw)
            => SaaSGame.Core.Sim.CloudDatacenter.OfficeClimate(sim, openHw);

        public static Dictionary<string, object> Row(Dictionary<string, object> sim)
            => SaaSGame.Core.Sim.CloudDatacenter.Row(sim);

        public static int TechTemperature(Dictionary<string, object> sim, Dictionary<string, object> row)
            => SaaSGame.Core.Sim.CloudDatacenter.TechTemperature(sim, row);

        public static double RoomTemperature(Dictionary<string, object> sim, string roomId)
            => SaaSGame.Core.Sim.CloudDatacenter.RoomTemperature(sim, roomId);

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> sim)
            => SaaSGame.Core.Sim.CloudDatacenter.Snapshot(sim);

        public static Dictionary<string, object> EquipmentReading(Dictionary<string, object> layout, Dictionary<string, object> cloud, Dictionary<string, object> item)
            => SaaSGame.Core.Sim.CloudDatacenter.EquipmentReading(layout, cloud, item);

        public static string Location(Dictionary<string, object> layout, Dictionary<string, object> item)
            => SaaSGame.Core.Sim.CloudDatacenter.Location(layout, item);
    }
}
