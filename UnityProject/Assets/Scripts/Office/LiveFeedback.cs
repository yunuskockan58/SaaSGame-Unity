using System;
using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.Office
{
    /// <summary>
    /// Read-only presentation layer for ledger edge notifications, environment alerts,
    /// and world-space crew status badges. Nothing here is serialized or advances the sim clock.
    /// </summary>
    public class LiveFeedback : MonoBehaviour
    {
        public const float Life = 2.65f;
        public const int MaxNotices = 3;

        public static readonly Dictionary<string, string> IconColors = new Dictionary<string, string>
        {
            ["coffee"] = "#8a5a33",
            ["sofa"] = "#2f8f5b",
            ["snack"] = "#2b7fb8",
            ["talk"] = "#2f6fdb",
            ["happy"] = "#e0486a",
            ["tired"] = "#6b5bd0",
            ["stress"] = "#d23b3b",
            ["hungry"] = "#d9822b",
            ["heat"] = "#e2542c",
            ["noise"] = "#c98a00",
            ["deskless"] = "#5a6b80",
            ["delivered"] = "#1f9d61",
        };

        [NonSerialized] public List<Dictionary<string, object>> Notices = new List<Dictionary<string, object>>();
        [NonSerialized] public Dictionary<int, Dictionary<string, object>> Badges = new Dictionary<int, Dictionary<string, object>>();
        [NonSerialized] public Action<Dictionary<string, object>, int, bool> onShowEnvironment;

        private readonly List<Dictionary<string, object>> _waiting = new List<Dictionary<string, object>>();
        private Dictionary<string, object> _last = new Dictionary<string, object>();
        private int _sessionId = -1;
        private int _revision = -1;
        private Dictionary<string, object> _air = new Dictionary<string, object>();
        private List<int> _airStamp = new List<int>();
        private float _relief;
        private bool _envDirty;
        private int _envLastDay = 1;
        private Dictionary<string, bool> _layoutFaults = new Dictionary<string, bool>();
        private OfficeCrew _crewRef;
        private readonly Dictionary<int, float> _deliveryTtl = new Dictionary<int, float>();
        private readonly Dictionary<string, Sprite> _spritesCache = new Dictionary<string, Sprite>();
        private readonly Dictionary<int, SpriteRenderer> _badges = new Dictionary<int, SpriteRenderer>();
        private float _paperScale = 1f;
        private Vector2 _paperPos = Vector2.zero;
        private bool _tr;
        private bool _visibleNotices;
        private GUIStyle _titleStyle;
        private GUIStyle _amountStyle;
        private Texture2D _bgTex;
        private Texture2D _dotTex;

        public void ResetSession()
        {
            _last.Clear();
            _sessionId = -1;
            _revision = -1;
            _air.Clear();
            _airStamp.Clear();
            _relief = 0f;
            _envDirty = false;
            _envLastDay = 1;
            _layoutFaults.Clear();
            Notices.Clear();
            _waiting.Clear();
            _deliveryTtl.Clear();
            HideBadges();
            _visibleNotices = false;
        }

        private void OnDestroy()
        {
            if (_crewRef != null)
            {
                _crewRef.DeliveryCompleted -= OnDeliveryCompleted;
                _crewRef = null;
            }
            foreach (var sr in _badges.Values)
            {
                if (sr != null) NodeHelpers.SafeDestroy(sr.gameObject);
            }
            _badges.Clear();
            foreach (var sp in _spritesCache.Values)
            {
                if (sp == null) continue;
                var tex = sp.texture;
                NodeHelpers.SafeDestroy(sp);
                if (tex != null) NodeHelpers.SafeDestroy(tex);
            }
            _spritesCache.Clear();
            if (_bgTex != null)
            {
                NodeHelpers.SafeDestroy(_bgTex);
                _bgTex = null;
            }
            if (_dotTex != null)
            {
                NodeHelpers.SafeDestroy(_dotTex);
                _dotTex = null;
            }
        }

        private static Dictionary<string, bool> AcFaults(Dictionary<string, object> layout)
        {
            var found = new Dictionary<string, bool>();
            if (layout == null) return found;
            var items = layout.GetDict("items");
            foreach (var kv in items)
            {
                if (kv.Value is Dictionary<string, object> row
                    && row.GetString("kind", "") == "ac"
                    && row.GetBool("fault", false))
                {
                    found[kv.Key] = true;
                }
            }
            return found;
        }

        public static Dictionary<string, object> Snapshot(Shift sim, Dictionary<string, bool> cachedFaults = null)
        {
            var office = sim.Office;
            var hist = office.GetDict("history");
            var cal = office.GetDict("calendar");
            if (cal.Count == 0 && sim.CalendarArchive != null) cal = sim.CalendarArchive;
            var hosts = sim.Hosts;
            var receipt = sim.LastSubscriptionReceipt();
            var baseFault = hosts.Count > 0
                ? hosts.GetBool("base_fault", false)
                : sim.Management.GetString("mode", "") == "fault";

            return new Dictionary<string, object>
            {
                ["milestone_tier"] = sim.MilestonesBook.Count,
                ["event_income"] = sim.CashDays.GetDict("today").GetInt("event_income", 0),
                ["subscription_day"] = receipt.GetInt("day", 0),
                ["subscription_gross"] = receipt.GetInt("amount", 0),
                ["cash"] = sim.Cash,
                ["gross"] = hist.GetInt("revenue", 0),
                ["job"] = office.GetString("job", ""),
                ["phase"] = sim.Phase,
                ["day"] = sim.Day,
                ["sales"] = sim.Sales,
                ["month"] = cal.GetInt("monthly_total", 0),
                ["paid"] = cal.GetInt("monthly_paid", 0),
                ["payroll"] = sim.PayrollPaid,
                ["base_fault"] = baseFault,
                ["faults"] = cachedFaults ?? AcFaults(sim.Studio),
                ["night"] = office.GetDict("night").GetString("status", ""),
            };
        }

        public static List<Dictionary<string, object>> EventsBetween(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            var events = new List<Dictionary<string, object>>();
            if (a == null || b == null || a.Count == 0 || b.Count == 0) return events;

            for (var tier = a.GetInt("milestone_tier", 0) + 1; tier <= b.GetInt("milestone_tier", 0); tier++)
                events.Add(new Dictionary<string, object> { ["kind"] = "milestone", ["tier"] = tier, ["amount"] = 0 });

            var income = Mathf.Max(0, b.GetInt("gross", 0) - a.GetInt("gross", 0));
            var aPhase = a.GetInt("phase", 0);
            if (aPhase == 5 || aPhase == 6)
                income += Mathf.Max(0, b.GetInt("sales", 0) - a.GetInt("sales", 0));
            if (b.GetInt("subscription_day", 0) > a.GetInt("subscription_day", 0))
                income += Mathf.Max(0, b.GetInt("subscription_gross", 0));
            income += Mathf.Max(0, b.GetInt("event_income", 0) - a.GetInt("event_income", 0));

            var assessed = Mathf.Max(0, b.GetInt("month", 0) - a.GetInt("month", 0));
            var monthlyPaid = Mathf.Max(0, b.GetInt("paid", 0) - a.GetInt("paid", 0));
            var wagesPaid = Mathf.Max(0, b.GetInt("payroll", 0) - a.GetInt("payroll", 0));

            if (income > 0) events.Add(new Dictionary<string, object> { ["kind"] = "receipt", ["amount"] = income });
            if (assessed > 0) events.Add(new Dictionary<string, object> { ["kind"] = "month", ["amount"] = -assessed });
            if (monthlyPaid > assessed) events.Add(new Dictionary<string, object> { ["kind"] = "debt", ["amount"] = -(monthlyPaid - assessed) });
            if (wagesPaid > 0) events.Add(new Dictionary<string, object> { ["kind"] = "wages", ["amount"] = -wagesPaid });

            var net = b.GetInt("cash", 0) - a.GetInt("cash", 0) - income + monthlyPaid + wagesPaid;
            var aJob = a.GetString("job", "");
            var bJob = b.GetString("job", "");
            var bPhase = b.GetInt("phase", 0);
            var cancelled = (aJob == "client" && aPhase == 1 && bPhase == 0 && bJob == "")
                || (aJob == "custom" && aPhase == 2 && bPhase == 2 && bJob == "")
                || (aJob == "contract" && bJob == "" && income == 0);
            if (cancelled)
                events.Add(new Dictionary<string, object> { ["kind"] = "cancel", ["amount"] = Mathf.Min(0, net) });
            else if (net != 0)
                events.Add(new Dictionary<string, object> { ["kind"] = net < 0 ? "expense" : "balance", ["amount"] = net });

            if (aJob == "product" && bJob == "" && bPhase == 5)
                events.Add(new Dictionary<string, object> { ["kind"] = "delivery", ["amount"] = 0 });

            var fault = b.GetBool("base_fault", false) && !a.GetBool("base_fault", false);
            var bFaults = b.TryGetValue("faults", out var bf) && bf is Dictionary<string, bool> bfd ? bfd : null;
            var aFaults = a.TryGetValue("faults", out var af) && af is Dictionary<string, bool> afd ? afd : null;
            if (bFaults != null)
            {
                foreach (var id in bFaults.Keys)
                {
                    if (aFaults == null || !aFaults.ContainsKey(id)) fault = true;
                }
            }
            if (fault) events.Add(new Dictionary<string, object> { ["kind"] = "fault", ["amount"] = 0 });
            if (b.GetString("night", "") == "waiting" && a.GetString("night", "") != "waiting")
                events.Add(new Dictionary<string, object> { ["kind"] = "incident", ["amount"] = 0 });

            return events;
        }

        private void OnDeliveryCompleted(int index) => _deliveryTtl[index] = 2.4f;

        private void HideBadges()
        {
            foreach (var sr in _badges.Values)
            {
                if (sr != null) sr.gameObject.SetActive(false);
            }
            Badges.Clear();
        }

        private static float DistToSeg(float px, float py, float x1, float y1, float x2, float y2)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            var len2 = dx * dx + dy * dy;
            if (len2 <= 0.0001f) return Mathf.Sqrt((px - x1) * (px - x1) + (py - y1) * (py - y1));
            var t = Mathf.Clamp01(((px - x1) * dx + (py - y1) * dy) / len2);
            var cx = x1 + dx * t;
            var cy = y1 + dy * t;
            return Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        }

        private static float IconDistance(string kind, float px, float sy)
        {
            var d = 99f;
            switch (kind)
            {
                case "coffee":
                    d = Mathf.Min(d, DistToSeg(px, sy, 18f, 26f, 39f, 26f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 18f, 26f, 18f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 39f, 26f, 39f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 18f, 34f, 23f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 23f, 43f, 34f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 34f, 43f, 39f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 39f, 28f, 44f, 30f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 44f, 30f, 44f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 44f, 34f, 39f, 36f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 24f, 21f, 25f, 17f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 31f, 21f, 32f, 17f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 17f, 47f, 43f, 47f));
                    break;
                case "sofa":
                    d = Mathf.Min(d, DistToSeg(px, sy, 17f, 34f, 17f, 22f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 17f, 22f, 46f, 22f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 46f, 22f, 46f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 15f, 30f, 21f, 31f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 21f, 31f, 21f, 35f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 21f, 35f, 41f, 35f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 41f, 35f, 41f, 31f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 41f, 31f, 47f, 30f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 47f, 30f, 47f, 41f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 15f, 30f, 15f, 41f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 15f, 41f, 47f, 41f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 19f, 42f, 19f, 45f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 43f, 42f, 43f, 45f));
                    break;
                case "snack":
                    d = Mathf.Min(d, DistToSeg(px, sy, 20f, 27f, 41f, 27f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 41f, 27f, 38f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 38f, 43f, 23f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 23f, 43f, 20f, 27f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 20f, 31f, 40f, 31f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 32f, 27f, 36f, 17f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 36f, 17f, 42f, 17f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 16f, 47f, 44f, 47f));
                    break;
                case "tired":
                    d = Mathf.Min(d, DistToSeg(px, sy, 15f, 25f, 45f, 25f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 45f, 25f, 45f, 40f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 45f, 40f, 15f, 40f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 15f, 40f, 15f, 25f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 46f, 29f, 49f, 29f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 49f, 29f, 49f, 36f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 49f, 36f, 46f, 36f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 20f, 30f, 25f, 30f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 25f, 30f, 25f, 35f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 25f, 35f, 20f, 35f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 20f, 35f, 20f, 30f));
                    break;
                case "stress":
                    d = Mathf.Min(d, DistToSeg(px, sy, 14f, 34f, 22f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 22f, 34f, 27f, 22f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 27f, 22f, 34f, 42f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 34f, 42f, 39f, 30f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 39f, 30f, 42f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 42f, 34f, 48f, 34f));
                    break;
                case "deskless":
                    d = Mathf.Min(d, DistToSeg(px, sy, 15f, 27f, 49f, 27f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 49f, 27f, 49f, 31f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 49f, 31f, 15f, 31f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 15f, 31f, 15f, 27f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 19f, 32f, 19f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 45f, 32f, 45f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 25f, 20f, 38f, 20f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 38f, 20f, 38f, 26f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 25f, 26f, 25f, 20f));
                    break;
                case "talk":
                    foreach (var x in new[] { 21f, 32f, 43f }) d = Mathf.Min(d, Mathf.Sqrt((px - x) * (px - x) + (sy - 30f) * (sy - 30f)) - 2.4f);
                    break;
                case "happy":
                    // A filled heart: two round lobes and a point.
                    var hx = Mathf.Abs(px - 32f);
                    d = Mathf.Min(d, Mathf.Sqrt((hx - 6.5f) * (hx - 6.5f) + (sy - 24.5f) * (sy - 24.5f)) - 7f);
                    if (sy >= 24.5f) d = Mathf.Min(d, (hx * 1.15f + sy - 43f) * 0.7f);
                    break;
                case "hungry":
                    foreach (var x in new[] { 20f, 24f, 28f }) d = Mathf.Min(d, DistToSeg(px, sy, x, 17f, x, 25f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 20f, 26f, 28f, 26f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 24f, 26f, 24f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 40f, 17f, 40f, 43f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 40f, 17f, 44f, 23f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 44f, 23f, 44f, 31f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 44f, 31f, 40f, 31f));
                    break;
                case "heat":
                    d = Mathf.Min(d, Mathf.Sqrt((px - 32f) * (px - 32f) + (sy - 39f) * (sy - 39f)) - 4f);
                    d = Mathf.Min(d, DistToSeg(px, sy, 32f, 20f, 32f, 38f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 39f, 18f, 44f, 18f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 39f, 25f, 44f, 25f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 39f, 32f, 44f, 32f));
                    break;
                case "noise":
                    d = Mathf.Min(d, DistToSeg(px, sy, 17f, 26f, 17f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 17f, 26f, 22f, 26f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 17f, 34f, 22f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 22f, 26f, 30f, 19f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 22f, 34f, 30f, 41f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 30f, 19f, 30f, 41f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 37f, 26f, 37f, 34f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 44f, 21f, 44f, 39f));
                    break;
                case "delivered":
                    d = Mathf.Min(d, DistToSeg(px, sy, 17f, 32f, 27f, 42f));
                    d = Mathf.Min(d, DistToSeg(px, sy, 27f, 42f, 47f, 20f));
                    break;
            }
            return d;
        }

        private static float RoundedRectSignedDist(float px, float py, float cx, float cy, float hw, float hh, float r)
        {
            var qx = Mathf.Abs(px - cx) - hw + r;
            var qy = Mathf.Abs(py - cy) - hh + r;
            var outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            var inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - r;
        }

        private Sprite GetBadgeSprite(string kind)
        {
            if (_spritesCache.TryGetValue(kind, out var cached) && cached != null) return cached;
            var hex = IconColors.TryGetValue(kind, out var c) ? c : "#5a6b80";
            ColorUtility.TryParseHtmlString(hex, out var inkColor);
            ColorUtility.TryParseHtmlString("#ffffff", out var bgColor);

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                var sy = size - 1 - y;
                for (var x = 0; x < size; x++)
                {
                    var px = (float)x;
                    var boxSdf = RoundedRectSignedDist(px, sy, 32f, 29.5f, 27f, 24.5f, 17f);
                    var inTail = sy >= 52f && sy <= 60f && Mathf.Abs(px - 32f) <= (60f - sy) * 0.75f;
                    var col = Color.clear;
                    if (boxSdf <= 0.75f)
                    {
                        if (boxSdf > -3.0f)
                            col = inkColor;
                        else
                        {
                            var iconD = IconDistance(kind, px, sy);
                            col = iconD <= 2.5f
                                ? Color.Lerp(inkColor, bgColor, Mathf.Clamp01((iconD - 1.75f) / 0.75f))
                                : bgColor;
                        }
                        if (boxSdf > 0f)
                            col.a *= Mathf.Clamp01(1f - boxSdf / 0.75f);
                    }
                    else if (inTail)
                    {
                        col = bgColor;
                    }
                    pixels[y * size + x] = col;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.2f), 64f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            _spritesCache[kind] = sprite;
            return sprite;
        }

        private void UpdateBadges(OfficeCrew crew, Camera cam, bool allowVisible, float delta)
        {
            if (crew == null) return;
            if (_crewRef != crew)
            {
                if (_crewRef != null) _crewRef.DeliveryCompleted -= OnDeliveryCompleted;
                _crewRef = crew;
                _crewRef.DeliveryCompleted += OnDeliveryCompleted;
            }
            var keys = new List<int>(_deliveryTtl.Keys);
            foreach (var k in keys)
            {
                _deliveryTtl[k] = Mathf.Max(0f, _deliveryTtl[k] - delta);
                if (_deliveryTtl[k] <= 0f) _deliveryTtl.Remove(k);
            }
            if (!allowVisible || cam == null || !crew.gameObject.activeInHierarchy)
            {
                if (Badges.Count > 0) HideBadges();
                return;
            }

            var next = new Dictionary<int, Dictionary<string, object>>();
            var count = Mathf.Min(crew.People.Count, crew.Records.Count);
            for (var i = 0; i < count; i++)
            {
                var actor = crew.People[i];
                if (actor == null || !actor.activeInHierarchy) continue;
                var rec = crew.Records[i];
                var state = crew.Bubble(i, _deliveryTtl.ContainsKey(i));
                if (string.IsNullOrEmpty(state)) continue;

                var mode = rec.GetString("mode", "away");
                var anchor = actor.transform.position + Vector3.up * (mode == "work" || state == "sofa" ? 1.46f : 1.66f);
                var vp = cam.WorldToViewportPoint(anchor);
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;

                if (!_badges.TryGetValue(i, out var sr) || sr == null)
                {
                    var go = new GameObject($"OfficeStatusBadge{i}");
                    // Not under the canvas: its scale would shrink the bubble with the window.
                    go.transform.SetParent(crew.transform, false);
                    sr = go.AddComponent<SpriteRenderer>();
                    _badges[i] = sr;
                }
                sr.sprite = GetBadgeSprite(state);
                sr.transform.position = anchor;
                sr.transform.rotation = cam.transform.rotation;
                var scale = Mathf.Clamp(cam.orthographicSize * 0.085f, 0.2f, 0.75f);
                sr.transform.localScale = Vector3.one * scale;
                sr.gameObject.SetActive(true);
                next[i] = new Dictionary<string, object>
                {
                    ["kind"] = state,
                    ["point"] = cam.WorldToScreenPoint(anchor),
                    ["node"] = sr.gameObject,
                };
            }
            foreach (var i in new List<int>(Badges.Keys))
            {
                if (!next.ContainsKey(i) && _badges.TryGetValue(i, out var sr) && sr != null)
                    sr.gameObject.SetActive(false);
            }
            Badges = next;
        }

        private void UpdateEnvironment(Shift sim, int revision, float dt, bool allowShow, Action<Dictionary<string, object>, int, bool> onShow)
        {
            if (sim == null || sim.Phase > 8 || sim.Office == null || sim.Office.Count == 0) return;
            var day = sim.Office.GetInt("day", 1);
            var minuteQuarter = Mathf.FloorToInt((float)(sim.Office.GetDouble("minute", 540.0) * 4.0));
            var stamp = new List<int> { revision, day, minuteQuarter };
            var sameStamp = _airStamp.Count == 3 && _airStamp[0] == stamp[0] && _airStamp[1] == stamp[1] && _airStamp[2] == stamp[2];
            var changed = dt == 0f || !sameStamp;
            if (changed)
            {
                var next = WorkstationConditions.Exposure(sim.State);
                if (_air.Count > 0 && _air.GetBool("open", false) && !next.GetBool("open", false))
                    _relief = 4.0f;
                if (next.GetBool("open", false)) _relief = 0f;
                _air = next;
                _airStamp = stamp;
                _envLastDay = day;
                _envDirty = true;
            }
            if (allowShow)
            {
                var expired = _relief > 0f && _relief <= dt;
                _relief = Mathf.Max(0f, _relief - dt);
                if (expired) _envDirty = true;
                var cb = onShow ?? onShowEnvironment;
                if ((changed || expired || _envDirty) && cb != null)
                {
                    _envDirty = false;
                    cb.Invoke(_air, _envLastDay, _relief > 0f);
                }
            }
        }

        public List<Dictionary<string, object>> Tick(
            Shift sim, float delta, bool playingSession, string stage, bool modalOpen, bool walk, bool building,
            OfficeCrew crew = null, Camera cam = null, bool trLocale = true,
            Vector2 paperPos = default, float paperScale = 1f,
            Action<Dictionary<string, object>, int, bool> onShowEnvironment = null)
        {
            var dt = Mathf.Max(0f, delta);
            var showBadges = stage == "play" && !walk && !building && !modalOpen;
            UpdateBadges(crew, cam, showBadges, dt);

            if (!playingSession || stage == "title" || stage == "create" || sim == null)
            {
                if (_sessionId != -1) ResetSession();
                _visibleNotices = false;
                return new List<Dictionary<string, object>>();
            }
            var id = sim.GetHashCode();
            if (id != _sessionId)
            {
                ResetSession();
                _sessionId = id;
            }
            var layout = sim.Studio;
            var revision = layout.GetList("log").Count;
            UpdateEnvironment(sim, revision, dt, stage == "play" && !building, onShowEnvironment);
            if (revision != _revision)
            {
                _revision = revision;
                _layoutFaults = AcFaults(layout);
            }
            var now = Snapshot(sim, _layoutFaults);
            var result = EventsBetween(_last, now);
            _last = now;

            _visibleNotices = stage == "play" && !modalOpen;
            if (_visibleNotices)
            {
                for (var i = Notices.Count - 1; i >= 0; i--)
                {
                    var age = (float)Notices[i].GetDouble("age", 0.0) + dt;
                    Notices[i]["age"] = age;
                    if (age >= Life) Notices.RemoveAt(i);
                }
            }
            foreach (var row in result)
            {
                var item = new Dictionary<string, object>(row) { ["age"] = 0f };
                if (item.GetString("kind", "") != "milestone" && _waiting.Count >= 12
                    && _waiting[_waiting.Count - 1].GetString("kind", "") == item.GetString("kind", ""))
                {
                    _waiting[_waiting.Count - 1]["amount"] =
                        _waiting[_waiting.Count - 1].GetInt("amount", 0) + item.GetInt("amount", 0);
                }
                else
                {
                    if (_waiting.Count >= 12) _waiting.RemoveAt(0);
                    _waiting.Add(item);
                }
            }
            if (_visibleNotices)
            {
                foreach (var rank in new[] { 2, 1 })
                {
                    for (var j = _waiting.Count - 1; j >= 0; j--)
                    {
                        if (Priority(_waiting[j].GetString("kind", "")) != rank || Notices.Count < MaxNotices) continue;
                        for (var i = 0; i < Notices.Count; i++)
                        {
                            if (Priority(Notices[i].GetString("kind", "")) < rank)
                            {
                                Notices.RemoveAt(i);
                                Notices.Add(_waiting[j]);
                                _waiting.RemoveAt(j);
                                break;
                            }
                        }
                    }
                }
                while (_waiting.Count > 0 && Notices.Count < MaxNotices)
                {
                    Notices.Add(_waiting[0]);
                    _waiting.RemoveAt(0);
                }
            }
            _tr = trLocale;
            _paperScale = paperScale > 0f ? paperScale : 1f;
            _paperPos = paperPos;
            return result;
        }

        private static int Priority(string kind)
        {
            if (kind == "fault" || kind == "incident") return 2;
            if (kind == "receipt" || kind == "cancel" || kind == "month" || kind == "delivery" || kind == "milestone") return 1;
            return 0;
        }

        private static string Caption(string kind, bool tr)
        {
            switch (kind)
            {
                case "receipt": return tr ? "Tahsilat" : "Payment received";
                case "balance": return tr ? "Kasa değişimi" : "Balance change";
                case "expense": return tr ? "Gider" : "Expense";
                case "cancel": return tr ? "İptal kesintisi" : "Cancellation fee";
                case "month": return tr ? "Yeni ay gideri" : "Monthly charge";
                case "debt": return tr ? "Borç ödemesi" : "Debt payment";
                case "wages": return tr ? "Bordro ödemesi" : "Payroll payment";
                case "fault": return tr ? "Klima arızası" : "Cooling fault";
                case "incident": return tr ? "Gece çağrısı" : "Night incident";
                case "delivery": return tr ? "Ürün hazır" : "Product ready";
                default: return "";
            }
        }

        private void EnsureGuiAssets()
        {
            if (_bgTex == null)
            {
                _bgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                _bgTex.SetPixel(0, 0, Color.white);
                _bgTex.Apply();
            }
            if (_dotTex == null)
            {
                const int d = 16;
                _dotTex = new Texture2D(d, d, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                var px = new Color[d * d];
                for (var y = 0; y < d; y++)
                {
                    for (var x = 0; x < d; x++)
                    {
                        var dist = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f));
                        px[y * d + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - (dist - 5.5f) / 1.5f));
                    }
                }
                _dotTex.SetPixels(px);
                _dotTex.Apply();
            }
            _titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
            _amountStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        }

        private void OnGUI()
        {
            if (!_visibleNotices || Notices.Count == 0) return;
            EnsureGuiAssets();

            ColorUtility.TryParseHtmlString("#122932", out var baseBg);
            ColorUtility.TryParseHtmlString("#cbefb7", out var posInk);
            ColorUtility.TryParseHtmlString("#f3c493", out var negInk);
            ColorUtility.TryParseHtmlString("#e3ebea", out var textInk);

            var scale = _paperScale;
            var offset = _paperPos;
            if (offset == Vector2.zero && Mathf.Approximately(scale, 1f) && Screen.width > 0 && Screen.height > 0 && (Screen.width != 1280 || Screen.height != 720))
            {
                scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
                offset = new Vector2((Screen.width - 1280f * scale) * 0.5f, (Screen.height - 720f * scale) * 0.5f);
            }

            var prevMatrix = GUI.matrix;
            var prevColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(new Vector3(offset.x, offset.y, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));

            for (var i = 0; i < Notices.Count; i++)
            {
                var n = Notices[i];
                var age = (float)n.GetDouble("age", 0.0);
                var alpha = Mathf.Min(1f, age / 0.09f + 0.30f) * Mathf.Clamp01((Life - age) / 0.62f);
                var kind = n.GetString("kind", "");
                var ink = (kind == "receipt" || kind == "delivery" || kind == "milestone") ? posInk : negInk;
                var title = kind == "milestone"
                    ? string.Format(_tr ? "Yeni şirket seviyesi: {0}" : "Company level {0} reached", n.GetInt("tier", 1))
                    : Caption(kind, _tr);
                var amt = n.GetInt("amount", 0);
                var amount = amt == 0 ? "" : (amt > 0 ? $"+${amt}" : $"−${Mathf.Abs(amt)}");

                var smallW = _titleStyle.CalcSize(new GUIContent(title)).x;
                var largeW = string.IsNullOrEmpty(amount) ? 0f : _amountStyle.CalcSize(new GUIContent(amount)).x;
                var gap = string.IsNullOrEmpty(amount) ? 0f : 13f;
                var w = Mathf.Ceil(smallW + largeW + gap + 38f);
                var x = 635f - w * 0.5f;
                var y = 270f + (Notices.Count - 1 - i) * 45f - 13f * (1f - Mathf.Exp(-2f * age));
                const float h = 37f;

                GUI.color = new Color(ink.r, ink.g, ink.b, 0.58f * alpha);
                GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), _bgTex);
                GUI.color = new Color(baseBg.r, baseBg.g, baseBg.b, 0.93f * alpha);
                GUI.DrawTexture(new Rect(x, y, w, h), _bgTex);

                GUI.color = new Color(ink.r, ink.g, ink.b, alpha);
                GUI.DrawTexture(new Rect(x + 9f, y + 15f, 6f, 6f), _dotTex);

                GUI.color = new Color(textInk.r, textInk.g, textInk.b, alpha);
                GUI.Label(new Rect(x + 22f, y + 1f, smallW + 4f, h), title, _titleStyle);
                if (!string.IsNullOrEmpty(amount))
                {
                    GUI.color = new Color(ink.r, ink.g, ink.b, alpha);
                    GUI.Label(new Rect(x + 22f + smallW + gap, y, largeW + 6f, h), amount, _amountStyle);
                }
            }
            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
        }
    }
}
