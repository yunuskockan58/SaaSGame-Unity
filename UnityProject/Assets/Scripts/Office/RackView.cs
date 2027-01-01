using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using SaaSGame.Core;

namespace SaaSGame.Office
{
    /// <summary>
    /// Where a bought unit sits in a cabinet. The cabinet models are empty and their shelves use the
    /// same numbers (rack() in art/office_kit.py), so a cabinet shows exactly what was installed in it.
    /// </summary>
    public static class RackView
    {
        public const float FirstShelf = 0.12f;
        public const float ShelfHeight = 0.185f;
        public const float FrontZ = 0.24f;

        public static float ShelfY(int slot) => FirstShelf + ShelfHeight * slot;

        public static float UnitHeight(int units) => ShelfHeight * Mathf.Max(1, units) - 0.02f;

        /// <summary>The coloured strip above the top shelf.</summary>
        public static Vector3 HeaderAt(int tier) => new Vector3(0f, tier > 0 ? 1.625f : 0.895f, 0.28f);

        public static string LightColor(Dictionary<string, object> unit)
        {
            if (!unit.GetBool("power", true)) return "#50616a";
            if (unit.GetBool("fault", false) || unit.GetBool("overheat", false)) return "#ff5a50";
            return unit.GetInt("temp", 2200) >= 3400 ? "#ffb53d" : "#35e08c";
        }

        public static IEnumerable<KeyValuePair<string, object>> Units(Dictionary<string, object> rack)
            => rack.GetDict("modules").Where(kv => kv.Value is Dictionary<string, object>).OrderBy(kv => kv.Key, StringComparer.Ordinal);

        /// <summary>Changes only when something visible changes, so a small temperature step does not redraw a cabinet.</summary>
        public static string Signature(Dictionary<string, object> rack)
        {
            var sb = new StringBuilder();
            foreach (var kv in Units(rack))
            {
                var unit = (Dictionary<string, object>)kv.Value;
                sb.Append(unit.GetString("type", "")).Append('@').Append(unit.GetInt("slot", 0)).Append(LightColor(unit)).Append(';');
            }
            return sb.ToString();
        }
    }
}
