using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class EquipmentCatalog
    {
        public static readonly List<Dictionary<string, object>> SERVER = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "name", "Workstation" }, { "id", "workstation" }, { "price", 125 }, { "compute", 2 }, { "slots", 0 }, { "heat", 2 }, { "daily", 9 } },
            new Dictionary<string, object> { { "name", "1U Sunucu" }, { "id", "server_1u" }, { "price", 190 }, { "compute", 3 }, { "slots", 1 }, { "heat", 3 }, { "daily", 13 } },
            new Dictionary<string, object> { { "name", "2U Sunucu" }, { "id", "server_2u" }, { "price", 275 }, { "compute", 5 }, { "slots", 2 }, { "heat", 5 }, { "daily", 19 } }
        };

        public static readonly List<Dictionary<string, object>> RACK = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "name", "Kompakt Rack" }, { "id", "rack_compact" }, { "price", 105 }, { "slots", 2 }, { "floor", 1 }, { "daily", 3 } },
            new Dictionary<string, object> { { "name", "Endüstriyel Rack" }, { "id", "rack_industrial" }, { "price", 185 }, { "slots", 4 }, { "floor", 2 }, { "daily", 5 } }
        };

        public static readonly List<Dictionary<string, object>> COOLER = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "name", "Duvar Soğutucu" }, { "id", "cooler_wall" }, { "price", 75 }, { "cooling", 4 }, { "floor", 0 }, { "daily", 4 } },
            new Dictionary<string, object> { { "name", "Zemin Soğutucu" }, { "id", "cooler_floor" }, { "price", 145 }, { "cooling", 7 }, { "floor", 1 }, { "daily", 8 } }
        };

        public static readonly List<Dictionary<string, object>> NETWORK = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "name", "Genişletilmiş Hat" }, { "id", "" }, { "price", 110 }, { "net", 3 }, { "daily", 2 } },
            new Dictionary<string, object> { { "name", "Yoğun Trafik Hattı" }, { "id", "" }, { "price", 180 }, { "net", 5 }, { "daily", 5 } }
        };

        public static List<Dictionary<string, object>> Tiers(int group)
        {
            switch (group)
            {
                case 0: return SERVER;
                case 1: return RACK;
                case 2: return COOLER;
                case 3: return NETWORK;
                default: return new List<Dictionary<string, object>>();
            }
        }

        public static Dictionary<string, object> State(List<int> picks)
        {
            Dictionary<string, object> server = picks[0] < 0 ? new Dictionary<string, object>() : SERVER[picks[0]];
            Dictionary<string, object> rack = picks[1] < 0 ? new Dictionary<string, object>() : RACK[picks[1]];
            Dictionary<string, object> cooler = picks[2] < 0 ? new Dictionary<string, object>() : COOLER[picks[2]];
            Dictionary<string, object> net = picks[3] < 0 ? new Dictionary<string, object>() : NETWORK[picks[3]];

            int compute = server.GetInt("compute", 1);
            int network = net.GetInt("net", 1);
            int thermal = cooler.GetInt("cooling", 2);
            int floorUsed = rack.GetInt("floor", 0) + cooler.GetInt("floor", 0) + (picks[0] == 0 ? 1 : 0);
            bool hasSlots = rack.GetInt("slots", 0) >= server.GetInt("slots", 0);
            bool fit = floorUsed <= 3;
            int coolingLimit = Math.Min(compute, (int)Math.Floor((compute * thermal) / (double)server.GetInt("heat", 1)));
            int cap = hasSlots && fit ? Math.Min(Math.Min(compute, network), coolingLimit) : 0;
            string reason = "Yeterli";

            if (!fit)
            {
                reason = "Yerleşim";
            }
            else if (!hasSlots)
            {
                reason = "Rack yuvası";
            }
            else if (cap == coolingLimit && coolingLimit < compute)
            {
                reason = "Soğutma";
            }
            else if (cap == network && network < compute)
            {
                reason = "Ağ";
            }
            else
            {
                reason = "İşlem";
            }

            return new Dictionary<string, object>
            {
                { "cap", cap },
                { "compute", compute },
                { "network", network },
                { "thermal", thermal },
                { "slot_need", server.GetInt("slots", 0) },
                { "slot_have", rack.GetInt("slots", 0) },
                { "floor", floorUsed },
                { "reason", reason },
                { "daily", server.GetInt("daily", 0) + rack.GetInt("daily", 0) + cooler.GetInt("daily", 0) + net.GetInt("daily", 0) }
            };
        }
    }
}
