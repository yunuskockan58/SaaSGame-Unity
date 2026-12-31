using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.Office
{
    /// <summary>
    /// Views of owned office items, not a second catalog or source of simulation state.
    /// </summary>
    public class StudioOwnedProps
    {
        private static Material _airflowMat;

        private static Material AirflowMaterial()
        {
            if (_airflowMat != null) return _airflowMat;
            var mat = NodeHelpers.CreateStandardMaterial(new Color(0.46f, 0.83f, 0.93f, 0.45f), 0f, 0.25f);
            NodeHelpers.SetStandardTransparency(mat, new Color(0.46f, 0.83f, 0.93f, 0.45f));
            mat.hideFlags = HideFlags.HideAndDontSave;
            _airflowMat = mat;
            return _airflowMat;
        }

        public static bool Fixture(string kind)
        {
            return !string.IsNullOrEmpty(kind) && (kind.StartsWith("office_") || kind.StartsWith("annex_"));
        }

        public static List<object> Signature(Shift s)
        {
            var h = s.Hosts;
            return new List<object>
            {
                s.UnitTier,
                s.RackTier,
                s.CoolerTier,
                h.GetString("extra", ""),
                PhysicalPlant.Bound(h, "annex"),
                PhysicalPlant.Bound(h, "rack"),
                s.OperationsSite().GetInt("room", 0),
            };
        }

        private static Color Hex(string html)
        {
            ColorUtility.TryParseHtmlString(html, out var c);
            return c;
        }

        public static void Draw(StudioScene sc, Dictionary<string, object> e, Transform parent, Vector3 at, float angle)
        {
            var n = NodeHelpers.CreateNode3D(e.GetString("kind", "prop"), parent);
            n.transform.localPosition = at;
            n.transform.localRotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up);
            var s = sc.Sim;
            var kind = e.GetString("kind", "");

            switch (kind)
            {
                case "decor_plant":
                    sc.Box(new Vector3(0f, 0.15f, 0f), new Vector3(0.38f, 0.30f, 0.38f), Hex("#ae795a"), n.transform);
                    sc.Box(new Vector3(0f, 0.30f, 0f), new Vector3(0.41f, 0.035f, 0.41f), Hex("#ce9875"), n.transform);
                    sc.Box(new Vector3(0f, 0.47f, 0f), new Vector3(0.043f, 0.32f, 0.04f), Hex("#705640"), n.transform);
                    for (var i = 0; i < 7; i++)
                    {
                        var a = i * 2.4f;
                        sc.Ball(new Vector3(0.11f * Mathf.Cos(a), 0.50f + 0.043f * i, 0.1f * Mathf.Sin(a)),
                            new Vector3(0.24f, 0.28f, 0.20f),
                            (i % 2 != 0) ? Hex("#56856c") : Hex("#739b7a"), n.transform);
                    }
                    break;

                case "decor_cabinet":
                    sc.Box(new Vector3(0f, 0.36f, 0f), new Vector3(1.15f, 0.72f, 0.44f), Hex("#957451"), n.transform);
                    sc.Box(new Vector3(0f, 0.74f, 0f), new Vector3(1.17f, 0.045f, 0.47f), Hex("#b38f64"), n.transform);
                    for (var i = 0; i < 3; i++)
                    {
                        sc.Box(new Vector3((i - 1) * 0.36f, 0.39f, 0.228f), new Vector3(0.34f, 0.56f, 0.034f), Hex("#ab8861"), n.transform);
                        sc.Box(new Vector3((i - 1) * 0.36f, 0.57f, 0.25f), new Vector3(0.13f, 0.027f, 0.025f), Hex("#d8b990"), n.transform);
                    }
                    var bookColors = new[] { Hex("#ba8069"), Hex("#658f87"), Hex("#d0af83") };
                    for (var i = 0; i < 5; i++)
                    {
                        sc.Box(new Vector3(-0.45f + i * 0.09f, 0.87f, -0.04f),
                            new Vector3(0.07f, 0.18f + 0.04f * (i % 2), 0.17f),
                            bookColors[i % 3], n.transform);
                    }
                    break;

                case "decor_rug":
                    var sz = StudioLayout.Two(StudioLayout.C.GetDict("assets").GetDict("decor_rug").GetList("span"));
                    var x = sz.X * 0.6f - 0.04f;
                    var z = sz.Y * 0.6f - 0.04f;
                    sc.Box(new Vector3(0f, 0.009f, 0f), new Vector3(x, 0.012f, z), Hex("#4a7474"), n.transform);
                    sc.Box(new Vector3(0f, 0.017f, 0f), new Vector3(x - 0.13f, 0.004f, z - 0.13f), Hex("#66918a"), n.transform);
                    foreach (var side in new[] { -1f, 1f })
                        sc.Box(new Vector3(0f, 0.02f, side * (z * 0.5f - 0.12f)), new Vector3(x - 0.16f, 0.003f, 0.027f), Hex("#b9b191"), n.transform);
                    break;

                case "office_rack":
                    sc.AddAsset(s.RackTier == 1 ? "rack_industrial" : "rack_compact", Vector3.zero,
                        s.RackTier == 1 ? 1.94f : 0.80f, 0f, n.transform);
                    break;

                case "office_unit":
                    var tier = s.GearEnabled ? Mathf.Clamp(s.UnitTier, 0, 2) : 1;
                    if (tier > 0)
                        sc.Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.54f, 0.5f, 0.52f), Hex("#4a606b"), n.transform);
                    var unitAssets = new[] { "workstation", "server_1u", "server_2u" };
                    var unitHeights = new[] { 0.51f, 0.044f, 0.088f };
                    sc.AddAsset(unitAssets[tier], Vector3.up * (tier > 0 ? 0.51f : 0f), unitHeights[tier], 0f, n.transform);
                    break;

                case "office_cooler":
                case "annex_cooler":
                case "annex_extra":
                    var tower = (kind == "office_cooler" && s.CoolerTier == 1)
                        || (kind == "annex_extra" && s.Hosts.GetString("extra", "") == "tower");
                    var y = tower ? 0f : 0.76f;
                    if (!tower)
                    {
                        sc.Box(new Vector3(0f, 0.56f, -0.11f), new Vector3(0.38f, 1.12f, 0.055f), Hex("#718187"), n.transform);
                        sc.Box(new Vector3(0f, 0.031f, -0.02f), new Vector3(0.43f, 0.062f, 0.26f), Hex("#63737a"), n.transform);
                    }
                    sc.AddAsset(tower ? "cooler_floor" : "cooler_wall", Vector3.up * y,
                        tower ? 0.82f : 0.36f, 0f, n.transform);
                    var status = sc.Box(tower ? new Vector3(0.24f, 0.74f, 0.145f) : new Vector3(0.09f, y + 0.31f, 0.06f),
                        new Vector3(0.055f, 0.031f, 0.022f), Hex("#79c6c1"), n.transform);
                    sc.RegisterOwnedClimateStatus(status);
                    var airflowMat = AirflowMaterial();
                    for (var i = 0; i < 3; i++)
                    {
                        var ribbon = sc.Box(
                            tower ? new Vector3((i - 1) * 0.12f, 0.52f, 0.19f) : new Vector3((i - 1) * 0.092f, y + 0.08f, 0.13f),
                            new Vector3(0.028f, 0.009f, 0.24f), Hex("#81cbdc"), n.transform);
                        ribbon.transform.localEulerAngles = new Vector3(0.32f * Mathf.Rad2Deg, 0f, 0f);
                        var r = ribbon.GetComponent<MeshRenderer>();
                        if (r != null)
                        {
                            r.sharedMaterial = airflowMat;
                            r.shadowCastingMode = ShadowCastingMode.Off;
                        }
                        sc.RegisterOwnedAirflow(ribbon);
                    }
                    break;

                case "annex_rack":
                case "annex_rack2":
                    sc.AddAsset("rack_compact", Vector3.zero, 0.88f, 0f, n.transform);
                    var hostKey = kind == "annex_rack" ? "annex" : "rack";
                    var installed = hostKey == "rack" || s.OperationsSite().GetInt("room", 0) == 2;
                    if (installed && PhysicalPlant.Bound(s.Hosts, hostKey) == "-")
                    {
                        sc.AddAsset("server_2u", new Vector3(0f, 0.47f, 0.16f), 0.088f, 0f, n.transform);
                        if (hostKey == "annex")
                            sc.AddAsset("server_1u", new Vector3(0f, 0.63f, 0.16f), 0.044f, 0f, n.transform);
                    }
                    var lens = sc.Box(new Vector3(0.06f, 0.80f, 0.23f), new Vector3(0.12f, 0.03f, 0.018f), Hex("#6bc4b5"), n.transform);
                    sc.RegisterOwnedHostStatus(lens);
                    break;
            }
        }
    }
}
