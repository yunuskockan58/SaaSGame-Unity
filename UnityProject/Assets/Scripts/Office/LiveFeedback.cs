using System;
using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.Office
{
    /// <summary>
    /// Read-only presentation layer for ledger edge notifications and world-space crew status badges.
    /// Nothing here is serialized or advances the sim clock.
    /// </summary>
    public class LiveFeedback : MonoBehaviour
    {
        public const float Life = 2.65f;
        public const int MaxNotices = 3;

        public static readonly Dictionary<string, string> IconColors = new Dictionary<string, string>
        {
            ["coffee"] = "#e9b17d",
            ["sofa"] = "#a7dcbb",
            ["snack"] = "#91d4ec",
            ["tired"] = "#f2d086",
            ["stress"] = "#f2a798",
            ["deskless"] = "#9cd9f0",
            ["delivered"] = "#bfe8a8",
        };

        public List<Dictionary<string, object>> Notices = new List<Dictionary<string, object>>();
        public Dictionary<int, Dictionary<string, object>> Badges = new Dictionary<int, Dictionary<string, object>>();

        private readonly List<Dictionary<string, object>> _waiting = new List<Dictionary<string, object>>();
        private Dictionary<string, object> _last = new Dictionary<string, object>();
        private int _sessionId = -1;
        private int _revision = -1;
        private Dictionary<string, object> _air = new Dictionary<string, object>();
        private List<int> _airStamp = new List<int>();
        private float _relief;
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

        public void ResetSession()
        {
            _last.Clear();
            _sessionId = -1;
            _revision = -1;
            _air.Clear();
            _airStamp.Clear();
            _relief = 0f;
            _layoutFaults.Clear();
            Notices.Clear();
            _waiting.Clear();
            _deliveryTtl.Clear();
            HideBadges();
        }

        private void OnDestroy()
        {
            foreach (var sr in _badges.Values)
            {
                if (sr != null) Destroy(sr.gameObject);
            }
            _badges.Clear();
            if (_bgTex != null) Destroy(_bgTex);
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

        public static string BadgeFor(Dictionary<string, object> w, bool hasSeat, bool delivered = false)
        {
            if (w == null) return "";
            var mode = w.GetString("mode", "away");
            var goal = w.GetString("goal", "rest");
            if (mode == "away" || goal == "exit") return "";
            if (delivered) return "delivered";
            if (mode == "break" && goal == "coffee") return "coffee";
            if (mode == "break" && (goal == "sofa" || goal == "snack") && !string.IsNullOrEmpty(w.GetString("social_id", "")))
                return goal;
            var needs = w.GetDict("needs");
            if (needs.GetDouble("stress", 0.0) >= 76.0) return "stress";
            if (needs.GetDouble("energy", 100.0) <= 28.0) return "tired";
            if (!hasSeat && mode == "idle" && (goal == "rest" || goal == "aisle" || goal == "window"))
                return "deskless";
            return "";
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

        private Sprite GetBadgeSprite(string kind)
        {
            if (_spritesCache.TryGetValue(kind, out var cached)) return cached;
            var hex = IconColors.TryGetValue(kind, out var c) ? c : "#e3ebea";
            ColorUtility.TryParseHtmlString(hex, out var ringColor);
            ColorUtility.TryParseHtmlString("#122932", out var bgColor);

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x - 31.5f) / 26f;
                    var dy = (y - 34f) / 24f;
                    var d2 = dx * dx + dy * dy;
                    if (d2 <= 1f)
                        pixels[y * size + x] = d2 >= 0.78f ? ringColor : bgColor;
                    else
                        pixels[y * size + x] = Color.clear;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.2f), 64f);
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
                var hasSeat = i < crew.Seats.Count && float.IsFinite(crew.Seats[i].x);
                var rec = crew.Records[i];
                var state = BadgeFor(rec, hasSeat, _deliveryTtl.ContainsKey(i));
                if (string.IsNullOrEmpty(state)) continue;

                var mode = rec.GetString("mode", "away");
                var anchor = actor.transform.position + Vector3.up * (mode == "work" || state == "sofa" ? 1.72f : 2.02f);
                var vp = cam.WorldToViewportPoint(anchor);
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;

                if (!_badges.TryGetValue(i, out var sr) || sr == null)
                {
                    var go = new GameObject($"OfficeStatusBadge{i}");
                    go.transform.SetParent(transform, false);
                    sr = go.AddComponent<SpriteRenderer>();
                    _badges[i] = sr;
                }
                sr.sprite = GetBadgeSprite(state);
                sr.transform.position = anchor;
                sr.transform.rotation = cam.transform.rotation;
                var scale = Mathf.Clamp(cam.orthographicSize * 29f / 720f, 0.2f, 1.5f);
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
            if (sim.Phase > 8 || sim.Office.Count == 0) return;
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
            }
            if (allowShow)
            {
                var expired = _relief > 0f && _relief <= dt;
                _relief = Mathf.Max(0f, _relief - dt);
                if (changed || expired) onShow?.Invoke(_air, day, _relief > 0f);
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

        private void OnGUI()
        {
            if (!_visibleNotices || Notices.Count == 0) return;
            if (_bgTex == null)
            {
                _bgTex = new Texture2D(1, 1);
                _bgTex.SetPixel(0, 0, Color.white);
                _bgTex.Apply();
            }
            _titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
            _amountStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };

            ColorUtility.TryParseHtmlString("#122932", out var baseBg);
            ColorUtility.TryParseHtmlString("#cbefb7", out var posInk);
            ColorUtility.TryParseHtmlString("#f3c493", out var negInk);
            ColorUtility.TryParseHtmlString("#e3ebea", out var textInk);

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
                var amount = amt == 0 ? "" : (amt > 0 ? $"+${amt}" : $"-${Mathf.Abs(amt)}");

                var x = _paperPos.x + (635f - 150f) * _paperScale;
                var y = _paperPos.y + (270f + (Notices.Count - 1 - i) * 45f - 13f * (1f - Mathf.Exp(-2f * age))) * _paperScale;
                var w = 300f * _paperScale;
                var h = 37f * _paperScale;

                GUI.color = new Color(baseBg.r, baseBg.g, baseBg.b, 0.93f * alpha);
                GUI.DrawTexture(new Rect(x, y, w, h), _bgTex);
                GUI.color = new Color(textInk.r, textInk.g, textInk.b, alpha);
                GUI.Label(new Rect(x + 14f, y, w * 0.65f, h), title, _titleStyle);
                if (!string.IsNullOrEmpty(amount))
                {
                    GUI.color = new Color(ink.r, ink.g, ink.b, alpha);
                    GUI.Label(new Rect(x + w * 0.6f, y, w * 0.36f, h), amount, _amountStyle);
                }
            }
            GUI.color = Color.white;
        }
    }
}
