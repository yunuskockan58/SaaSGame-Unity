using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// Product Development Studio panel (Mad Games Tycoon style) with weight sliders,
    /// feature cards, ship/QA polish preview, and launch score history.
    /// </summary>
    public static class ProductStudioPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#83dbc7");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color CardInner = MenuStyle071.WorkInset;
        public static readonly Color Danger = Hex("#ffab96");

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sz, Color c, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, t, x, y, w, h, sz, c);
            if (lbl != null) lbl.alignment = align;
            return lbl;
        }

        private static TextMeshProUGUI Wrap(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sz, Color c)
        {
            var lbl = MenuStyle071.Label(p, t, sz, c);
            lbl.name = id;
            lbl.textWrappingMode = TextWrappingModes.Normal;
            lbl.overflowMode = TextOverflowModes.Truncate;
            MenuStyle071.Place(lbl.rectTransform, x, y, w, h);
            return lbl;
        }

        private static Button Btn(Menu080 sc, Transform p, string id, string t, Action cb, float x, float y, float w, float h = 36f, bool hot = false)
        {
            var b = sc.Btn(id, t, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            return MenuStyle071.Nav(b, w, h, hot, 14);
        }

        private static string ProductName(Menu080 sc, string pid)
        {
            var spec = ProductPortfolio.Catalog().GetDict(pid);
            return sc.Tx(spec.GetString("name_tr", pid), spec.GetString("name_en", pid));
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

        public static Dictionary<string, object> EnsureDraft(Menu080 sc)
        {
            var mm = sc.ManagementMenu;
            if (mm.StudioDraft == null || mm.StudioDraft.Count == 0)
            {
                var snap = ProductStudio.Snapshot(sc.Sim.State);
                mm.StudioDraft = snap.GetDict("draft").Duplicate(true);
            }
            return mm.StudioDraft;
        }

        private static void SelectProduct(Menu080 sc, string pid)
        {
            var d = EnsureDraft(sc);
            d["product"] = pid;
            if (sc.Sim.State.GetDict("product_studio").Count > 0)
                d["weights"] = ProductStudio.IdealWeights(pid);
            sc.ManagementMenu.StudioNote = "";
            sc.Refresh();
        }

        private static void SetAxis(float val, Menu080 sc, string axis, TextMeshProUGUI valLabel, TextMeshProUGUI sumLabel, Transform rootPanel)
        {
            var d = EnsureDraft(sc);
            var w = d.GetDict("weights");
            int rounded = Mathf.RoundToInt(val / 5f) * 5;
            w[axis] = rounded;
            d["weights"] = w;
            if (valLabel != null) valLabel.text = $"{rounded}%";
            int total = ProductStudio.WeightsSum(w);
            if (sumLabel != null)
            {
                sumLabel.text = string.Format(sc.Tx("Toplam: %{0}", "Total: {0}%"), total);
                sumLabel.color = total == 100 ? MenuStyle071.Lime : Danger;
            }
            UpdatePreviewWidgets(sc, rootPanel, d);
        }

        private static void ToggleFeature(bool pressed, Menu080 sc, string fid)
        {
            var d = EnsureDraft(sc);
            var raw = d.GetList("features");
            bool contains = false;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i]?.ToString() == fid) { contains = true; break; }
            }
            if (pressed && !contains) raw.Add(fid);
            else if (!pressed && contains) raw.RemoveAll(x => x?.ToString() == fid);
            var normalized = ProductStudio.NormalizeFeatures(raw);
            var outList = new List<object>(normalized.Count);
            for (int i = 0; i < normalized.Count; i++) outList.Add(normalized[i]);
            d["features"] = outList;
            sc.ManagementMenu.StudioNote = "";
            sc.Refresh();
        }

        private static void ApplyPreset(Menu080 sc, string mode)
        {
            var d = EnsureDraft(sc);
            string pid = d.GetString("product", "booking");
            if (mode == "balanced")
            {
                d["weights"] = ProductStudio.BalancedWeights();
            }
            else if (mode == "ideal")
            {
                d["weights"] = ProductStudio.IdealWeights(pid);
            }
            else if (mode == "auto")
            {
                var w = d.GetDict("weights");
                int total = ProductStudio.WeightsSum(w);
                if (total <= 0)
                {
                    d["weights"] = ProductStudio.BalancedWeights();
                }
                else
                {
                    int running = 0;
                    var newW = new Dictionary<string, object>();
                    for (int i = 0; i < ProductStudio.Axes.Count; i++)
                    {
                        string ax = ProductStudio.Axes[i];
                        if (i == ProductStudio.Axes.Count - 1)
                        {
                            newW[ax] = Mathf.Clamp(100 - running, 0, 100);
                        }
                        else
                        {
                            int scaled = Mathf.Clamp(Mathf.RoundToInt(w.GetInt(ax, 0) * 100f / total), 0, 100 - running);
                            newW[ax] = scaled;
                            running += scaled;
                        }
                    }
                    d["weights"] = newW;
                }
            }
            sc.ManagementMenu.StudioNote = "";
            sc.Refresh();
        }

        private static string ReasonText(Menu080 sc, string reason) => reason switch
        {
            "weights_sum" => sc.Tx("Ağırlık toplamı %100 olmalıdır.", "Weights must total 100%."),
            "inactive_product" => sc.Tx("Bu ürün henüz aktif değil.", "This product is not active yet."),
            "qa_busy" => sc.Tx("Devam eden bir QA cila süreci var.", "A QA polish cycle is already running."),
            "phase" => sc.Tx("Canlı SaaS iş günü gerekiyor.", "Requires an active live SaaS workday."),
            "cash" => sc.Tx("Stüdyo geliştirme için kasa yetersiz.", "Insufficient cash for studio development."),
            "time" => sc.Tx("Bugün yeterli kurucu saati kalmadı.", "Not enough founder hours left today."),
            _ => sc.Tx("İşlem tamamlanamadı.", "Action could not be completed."),
        };

        private static void LaunchDecision(Menu080 sc, string decision)
        {
            var d = EnsureDraft(sc);
            var res = ProductStudio.Launch(sc.Sim.State, decision, d.GetString("product", "booking"), d.GetDict("weights"), d.GetList("features"));
            if (res.GetBool("ok", false))
            {
                var data = res.GetDict("data");
                if (decision == "polish")
                    sc.ManagementMenu.StudioNote = string.Format(sc.Tx("QA cila başlatıldı ({0} iş günü).", "QA polish started ({0} workdays)."), data.GetInt("days_total", 1));
                else
                    sc.ManagementMenu.StudioNote = string.Format(sc.Tx("Yayınlandı: {0}/100 · +{1} destek talebi.", "Shipped: {0}/100 · +{1} support tickets."), data.GetInt("score", 0), data.GetInt("queue_added", 0));
            }
            else
            {
                sc.ManagementMenu.StudioNote = ReasonText(sc, res.GetString("reason", ""));
            }
            sc.Refresh();
        }

        private static T FindDeep<T>(Transform root, string name) where T : Component
        {
            if (root == null) return null;
            if (root.name == name) return root.GetComponent<T>();
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeep<T>(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static Color ScoreColor(int score) => score >= 80 ? MenuStyle071.Lime : (score >= 55 ? MenuStyle071.Gold : Danger);

        private static void UpdatePreviewWidgets(Menu080 sc, Transform panel, Dictionary<string, object> d)
        {
            var snap = ProductStudio.Snapshot(sc.Sim.State);
            string pid = d.GetString("product", "booking");
            var pv = ProductStudio.Preview(pid, d.GetDict("weights"), d.GetList("features"));
            bool qaBusy = snap.GetDict("qa_pending").Count > 0;
            bool live = snap.GetDict("live_products").GetBool(pid, false);

            var stats = FindDeep<TextMeshProUGUI>(panel, "StudioPreviewStats");
            var shipSc = FindDeep<TextMeshProUGUI>(panel, "StudioShipScore");
            var shipMt = FindDeep<TextMeshProUGUI>(panel, "StudioShipMeta");
            var polSc = FindDeep<TextMeshProUGUI>(panel, "StudioPolishScore");
            var polMt = FindDeep<TextMeshProUGUI>(panel, "StudioPolishMeta");
            var shipBtn = FindDeep<Button>(panel, "StudioShipNowBtn");
            var polBtn = FindDeep<Button>(panel, "StudioPolishBtn");

            if (!pv.GetBool("valid", false))
            {
                if (stats != null)
                {
                    stats.text = string.Format(sc.Tx("Ağırlık toplamı {0}% — %100 olmalı.", "Weight total {0}% — must equal 100%."), pv.GetInt("sum", 0));
                    stats.color = Danger;
                }
                if (shipSc != null) shipSc.text = "—";
                if (polSc != null) polSc.text = "—";
                if (shipMt != null) shipMt.text = sc.Tx("Geçersiz dağılım.", "Invalid split.");
                if (polMt != null) polMt.text = sc.Tx("Geçersiz dağılım.", "Invalid split.");
                if (shipBtn != null) shipBtn.interactable = false;
                if (polBtn != null) polBtn.interactable = false;
                return;
            }

            var sn = pv.GetDict("ship_now");
            var po = pv.GetDict("polish");
            if (stats != null)
            {
                stats.text = string.Format(
                    sc.Tx("Uyum {0}/60 · Süre {1}g · CPU {2:+#;-#;0} / Isı {3:+#;-#;0} · Bug {4}",
                          "Fit {0}/60 · Time {1}d · CPU {2:+#;-#;0} / Heat {3:+#;-#;0} · Bugs {4}"),
                    po.GetInt("fit", 0), po.GetInt("dev_days", 0), po.GetInt("cpu_load", 0), po.GetInt("heat_load", 0), po.GetInt("bugs_initial", 0));
                stats.color = Sea;
            }
            if (shipSc != null)
            {
                int sv = sn.GetInt("score", 0);
                shipSc.text = $"{sv} / 100";
                shipSc.color = ScoreColor(sv);
            }
            if (shipMt != null)
            {
                shipMt.text = string.Format(
                    sc.Tx("${0} · {1}sa · Bug {2}\nKuyruk +{3} · Erken −{4}", "${0} · {1}h · Bugs {2}\nQueue +{3} · Rush −{4}"),
                    sn.GetInt("cost", 0), sn.GetInt("hours", 0), sn.GetInt("bugs_remaining", 0), sn.GetInt("queue_added", 0), sn.GetInt("rush_penalty", 0));
            }
            if (polSc != null)
            {
                int pvScore = po.GetInt("score", 0);
                polSc.text = $"{pvScore} / 100";
                polSc.color = ScoreColor(pvScore);
            }
            if (polMt != null)
            {
                polMt.text = string.Format(
                    sc.Tx("${0} · {1}sa · +{2}g QA\nBug {3}→{4} · Talep +{5}", "${0} · {1}h · +{2}d QA\nBugs {3}→{4} · Demand +{5}"),
                    po.GetInt("cost", 0), po.GetInt("hours", 0), po.GetInt("polish_days", 0), po.GetInt("bugs_initial", 0), po.GetInt("bugs_remaining", 0), po.GetInt("demand_bonus", 0));
            }
            if (shipBtn != null)
            {
                var t = shipBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (t != null) t.text = string.Format(sc.Tx("Hemen (${0} · {1}sa)", "Ship Now (${0} · {1}h)"), sn.GetInt("cost", 0), sn.GetInt("hours", 0));
                shipBtn.interactable = !qaBusy && live;
            }
            if (polBtn != null)
            {
                var t = polBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (t != null) t.text = string.Format(sc.Tx("Cila QA (${0} · {1}sa)", "Polish QA (${0} · {1}h)"), po.GetInt("cost", 0), po.GetInt("hours", 0));
                polBtn.interactable = !qaBusy && live;
            }
        }

        private static string FeatStats(Menu080 sc, Dictionary<string, object> f)
        {
            string txt = string.Format(
                sc.Tx("${0} · {1}sa · +{2} Talep · {3}g · {4} Bug", "${0} · {1}h · +{2} Dem · {3}d · {4} Bug"),
                f.GetInt("dev_cost", 0), f.GetInt("dev_hours", 0), f.GetInt("value", 0), f.GetInt("dev_days", 0), f.GetInt("bug_risk", 0));
            int cpu = f.GetInt("cpu", 0);
            int heat = f.GetInt("heat", 0);
            if (cpu != 0) txt += $" · {cpu:+#;-#;0} CPU";
            if (heat != 0) txt += string.Format(sc.Tx(" · {0:+#;-#;0} Isı", " · {0:+#;-#;0} Heat"), heat);
            return txt;
        }

        private static Slider CreateSlider(Transform parent, string name, float x, float y, float w, float h, float initial, Action<float> onChanged)
        {
            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            MenuStyle071.Place(root, x, y, w, h);

            var bg = UiHelpers.CreatePanel("Background", root, Hex("#BDCAD8"));
            bg.anchorMin = new Vector2(0f, 0.35f);
            bg.anchorMax = new Vector2(1f, 0.65f);
            bg.offsetMin = Vector2.zero;
            bg.offsetMax = Vector2.zero;

            var fillArea = new GameObject("FillArea", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(root, false);
            fillArea.anchorMin = new Vector2(0f, 0.35f);
            fillArea.anchorMax = new Vector2(1f, 0.65f);
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;

            var fill = UiHelpers.CreatePanel("Fill", fillArea, Hex("#36537E"));
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            var handleArea = new GameObject("HandleArea", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(root, false);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(6f, 0f);
            handleArea.offsetMax = new Vector2(-6f, 0f);

            var handle = UiHelpers.CreatePanel("Handle", handleArea, Hex("#F1F5F9"));
            MenuStyle071.ApplyBoxBorder(handle.gameObject, Hex("#36537E"), false);
            handle.sizeDelta = new Vector2(14f, 0f);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.wholeNumbers = true;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.SetValueWithoutNotify(initial);
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var snap = ProductStudio.Snapshot(sc.Sim.State);
            var d = EnsureDraft(sc);
            string pid = d.GetString("product", "booking");
            var cat = ProductStudio.Catalog();
            var liveProducts = snap.GetDict("live_products");

            var p = new GameObject("ProductStudioPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            p.SetParent(parent, false);
            MenuStyle071.Place(p, 0, 0, 941, 576);

            Line(sc, p, "StudioTitle", sc.Tx("Ürün Geliştirme Stüdyosu", "Product Development Studio"), 24, 10, 660, 38, 26, MenuStyle071.Ink);

            for (int i = 0; i < ProductStudio.Products.Count; i++)
            {
                string key = ProductStudio.Products[i];
                bool live = liveProducts.GetBool(key, false);
                string caption = ProductName(sc, key) + (!live ? " · " + sc.Tx("Kilitli", "Locked") : "");
                string capKey = key;
                var pb = Btn(sc, p, "StudioProd" + Cap(key), caption, () => SelectProduct(sc, capKey), 24 + i * 225, 55, 217, 36, key == pid);
                var ptmp = pb.GetComponentInChildren<TextMeshProUGUI>();
                if (ptmp != null) ptmp.fontSize = 13;
            }

            // Left column: 4 Weight sliders card
            var wcard = MenuStyle071.Surface(p, 24, 99, 438, 222, Card);
            wcard.name = "StudioWeightsCard";
            Line(sc, wcard, "StudioWeightsTitle", sc.Tx("Ağırlık Profili", "Weight Profile"), 14, 7, 230, 24, 16, MenuStyle071.Ink);
            var weights = d.GetDict("weights");
            int total = ProductStudio.WeightsSum(weights);
            var sumLbl = Line(sc, wcard, "StudioWeightSum", string.Format(sc.Tx("Toplam: %{0}", "Total: {0}%"), total), 250, 7, 174, 24, 15, total == 100 ? MenuStyle071.Lime : Danger, TextAlignmentOptions.Right);

            var axisLabels = cat.GetDict("axis_labels");
            for (int i = 0; i < ProductStudio.Axes.Count; i++)
            {
                string ax = ProductStudio.Axes[i];
                float ry = 38f + i * 33f;
                var axDict = axisLabels.GetDict(ax);
                Line(sc, wcard, "StudioAxisLbl_" + ax, sc.Tx(axDict.GetString("tr", ax), axDict.GetString("en", ax)), 14, ry, 170, 26, 14, MenuStyle071.Muted);
                int curVal = weights.GetInt(ax, 0);
                var valLbl = Line(sc, wcard, "StudioVal_" + ax, $"{curVal}%", 364, ry, 60, 26, 14, MenuStyle071.Ink, TextAlignmentOptions.Right);
                string capAx = ax;
                CreateSlider(wcard, "StudioSlider_" + ax, 188, ry + 2, 170, 22, curVal, v => SetAxis(v, sc, capAx, valLbl, sumLbl, p));
            }

            Btn(sc, wcard, "StudioPresetBalanced", sc.Tx("Dengeli 25%", "Balanced 25%"), () => ApplyPreset(sc, "balanced"), 14, 176, 128, 34);
            Btn(sc, wcard, "StudioPresetIdeal", sc.Tx("Ürün İdeali", "Product Ideal"), () => ApplyPreset(sc, "ideal"), 149, 176, 134, 34, true);
            Btn(sc, wcard, "StudioAutoBalance", sc.Tx("%100 Dengele", "Balance 100%"), () => ApplyPreset(sc, "auto"), 290, 176, 134, 34);

            // Left column: 6 Feature Cards
            var fcard = MenuStyle071.Surface(p, 24, 329, 438, 229, Card);
            fcard.name = "StudioFeaturesCard";
            Line(sc, fcard, "StudioFeaturesTitle", sc.Tx("Sürüm Özellik Kartları", "Release Feature Cards"), 14, 7, 400, 24, 16, MenuStyle071.Ink);
            var chosen = d.GetList("features");
            var catFeatures = cat.GetList("features");
            for (int i = 0; i < catFeatures.Count; i++)
            {
                if (!(catFeatures[i] is Dictionary<string, object> f)) continue;
                string fid = f.GetString("id", "");
                int col = i % 2;
                int row = i / 2;
                bool selected = false;
                for (int k = 0; k < chosen.Count; k++)
                {
                    if (chosen[k]?.ToString() == fid) { selected = true; break; }
                }
                var tile = MenuStyle071.Surface(fcard, 14 + col * 209, 34 + row * 63, 200, 60, selected ? Hex("#CBE3D4") : CardInner);
                tile.name = "StudioFeatTile_" + fid;
                MenuStyle071.ApplyBoxBorder(tile.gameObject, selected ? Hex("#96C2A7") : Hex("#B6C4D4"), false);

                string capFid = fid;
                var togBtn = UiHelpers.CreateButton("StudioFeat_" + fid, tile, (selected ? "☑ " : "☐ ") + sc.Tx(f.GetString("name_tr", fid), f.GetString("name_en", fid)), () => ToggleFeature(!selected, sc, capFid));
                MenuStyle071.Place(togBtn.GetComponent<RectTransform>(), 4, 1, 192, 24);
                MenuStyle071.ApplyButtonColors(togBtn, Color.clear, Hex("#1E293B14"), Hex("#1E293B24"), Color.clear, Color.clear, selected ? MenuStyle071.Lime : MenuStyle071.Ink, MenuStyle071.Muted, 13, false);
                var tlbl = togBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (tlbl != null) tlbl.alignment = TextAlignmentOptions.Left;

                var statLbl = Line(sc, tile, "StudioFeatStat_" + fid, FeatStats(sc, f), 8, 28, 186, 30, 10, Sea);
                if (statLbl != null) statLbl.textWrappingMode = TextWrappingModes.Normal;
            }

            // Right column: Preview & Decision Card
            var pcard = MenuStyle071.Surface(p, 474, 99, 443, 251, Card);
            pcard.name = "StudioPreviewCard";
            Line(sc, pcard, "StudioPreviewTitle", sc.Tx("Lansman Önizleme ve Karar", "Launch Preview & Decision"), 14, 7, 415, 24, 16, MenuStyle071.Ink);
            Line(sc, pcard, "StudioPreviewStats", "", 14, 34, 415, 24, 13, Sea);

            var shipBox = MenuStyle071.Surface(pcard, 14, 63, 203, 102, CardInner);
            shipBox.name = "StudioShipBox";
            Line(sc, shipBox, "StudioShipTitle", sc.Tx("Hemen Yayınla", "Ship Now"), 10, 6, 183, 22, 14, MenuStyle071.Ink);
            Line(sc, shipBox, "StudioShipScore", "—", 10, 28, 183, 30, 22, MenuStyle071.Gold);
            Wrap(sc, shipBox, "StudioShipMeta", "", 10, 60, 183, 38, 12, MenuStyle071.Muted);

            var polBox = MenuStyle071.Surface(pcard, 226, 63, 203, 102, CardInner);
            polBox.name = "StudioPolishBox";
            Line(sc, polBox, "StudioPolishTitle", sc.Tx("Cila Yap (QA)", "Polish (QA)"), 10, 6, 183, 22, 14, Sea);
            Line(sc, polBox, "StudioPolishScore", "—", 10, 28, 183, 30, 22, MenuStyle071.Lime);
            Wrap(sc, polBox, "StudioPolishMeta", "", 10, 60, 183, 38, 12, MenuStyle071.Muted);

            var qa = snap.GetDict("qa_pending");
            if (qa.Count > 0)
            {
                var qaBar = MenuStyle071.Surface(pcard, 14, 173, 415, 66, Hex("#CBE3D4"));
                qaBar.name = "StudioQAPendingBar";
                Line(sc, qaBar, "StudioQATitle", string.Format(sc.Tx("QA Cila Sürüyor · {0}", "QA Polish Active · {0}"), ProductName(sc, qa.GetString("product", ""))), 12, 6, 391, 24, 15, MenuStyle071.Lime);
                Line(sc, qaBar, "StudioQARemaining", string.Format(sc.Tx("Kalan: {0}/{1} iş günü · Tamamlanınca otomatik yayınlanır.", "Left: {0}/{1} workdays · Ships automatically when done."), qa.GetInt("days_left", 0), qa.GetInt("days_total", 1)), 12, 34, 391, 24, 13, MenuStyle071.Ink);
            }
            else
            {
                Btn(sc, pcard, "StudioShipNowBtn", sc.Tx("Hemen Yayınla", "Ship Now"), () => LaunchDecision(sc, "ship_now"), 14, 174, 203, 40);
                Btn(sc, pcard, "StudioPolishBtn", sc.Tx("Cila Yap (QA)", "Polish (QA)"), () => LaunchDecision(sc, "polish"), 226, 174, 203, 40, true);
                string note = sc.ManagementMenu.StudioNote ?? "";
                Color noteCol = MenuStyle071.Gold;
                if (string.IsNullOrEmpty(note) && !liveProducts.GetBool(pid, false))
                {
                    note = sc.Tx("Bu ürün hattını önce Ürün ve Aboneler'de başlat.", "Activate this product line in Product & Subscribers first.");
                }
                else if (string.IsNullOrEmpty(note))
                {
                    var q = snap.GetDict("quality").GetDict(pid);
                    if (q.GetBool("has_release", false))
                    {
                        int eff = q.GetInt("effective_score", 0);
                        if (q.GetInt("decay", 0) > 0)
                        {
                            note = string.Format(sc.Tx("Aktif: {0}/100 (Eskime −{1} → {2}) · Gelir ×{3:F2}", "Active: {0}/100 (Decay −{1} → {2}) · Rev ×{3:F2}"), q.GetInt("base_score", 0), q.GetInt("decay", 0), eff, q.GetDouble("revenue_mult", 1.0));
                            noteCol = eff < 50 ? Danger : MenuStyle071.Gold;
                        }
                        else
                        {
                            note = string.Format(sc.Tx("Aktif sürüm: {0}/100 · Gelir ×{1:F2} · Talep {2:+#;-#;0}", "Active version: {0}/100 · Rev ×{1:F2} · Demand {2:+#;-#;0}"), eff, q.GetDouble("revenue_mult", 1.0), q.GetInt("demand_delta", 0));
                            noteCol = eff >= 85 ? MenuStyle071.Lime : Sea;
                        }
                    }
                    else noteCol = MenuStyle071.Muted;
                }
                Line(sc, pcard, "StudioNote", note, 14, 220, 415, 24, 13, noteCol);
            }

            // Right column: Launch Score Card & History
            var rcard = MenuStyle071.Surface(p, 474, 358, 443, 200, Card);
            rcard.name = "StudioReportCard";
            Line(sc, rcard, "StudioReportTitle", sc.Tx("Lansman Puan Kartı", "Launch Score Card"), 14, 7, 415, 24, 16, MenuStyle071.Ink);

            var latest = snap.GetDict("latest");
            if (latest.Count == 0)
            {
                Wrap(sc, rcard, "StudioLastEmpty", sc.Tx("Henüz stüdyo lansmanı yok. Yukarıdan profili ayarlayıp Hemen Yayınla veya Cila Yap (QA) seç.", "No studio launches yet. Configure a profile above and pick Ship Now or Polish (QA)."), 14, 38, 415, 58, 13, MenuStyle071.Muted);
            }
            else
            {
                int scVal = latest.GetInt("score", 0);
                Line(sc, rcard, "StudioLastScore", $"{scVal} / 100", 14, 32, 126, 36, 25, ScoreColor(scVal));
                string decTxt = latest.GetString("decision", "") == "polish" ? sc.Tx("QA Cila", "QA Polish") : sc.Tx("Hemen", "Ship Now");
                Line(sc, rcard, "StudioLastMeta", $"{ProductName(sc, latest.GetString("product", ""))} · {decTxt} · {sc.Tx("Gün", "Day")} {latest.GetInt("day", 1)}", 142, 37, 287, 26, 14, MenuStyle071.Ink);
                var bd = latest.GetDict("breakdown");
                Wrap(sc, rcard, "StudioLastBreakdown",
                    string.Format(sc.Tx("Uyum +{0} · Özellik +{1} · Cila +{2} · Bug −{3} · Erken −{4} (Bug: {5}→{6})", "Fit +{0} · Feat +{1} · Polish +{2} · Bug −{3} · Rush −{4} (Bugs: {5}→{6})"),
                        bd.GetInt("fit", 0), bd.GetInt("feature_value", 0), bd.GetInt("polish_bonus", 0), bd.GetInt("bug_penalty", 0), bd.GetInt("rush_penalty", 0), bd.GetInt("bugs_initial", 0), bd.GetInt("bugs_remaining", 0)),
                    14, 68, 415, 36, 12, MenuStyle071.Muted);
                Line(sc, rcard, "StudioLastEffects",
                    string.Format(sc.Tx("Güven {0:+#;-#;0} · Memn. {1:+#;-#;0} · Kuyruk +{2} · Talep +{3}", "Trust {0:+#;-#;0} · Sat {1:+#;-#;0} · Queue +{2} · Leads +{3}"),
                        latest.GetInt("trust_delta", 0), latest.GetInt("sat_delta", 0), latest.GetInt("queue_added", 0), latest.GetInt("leads_added", 0)),
                    14, 104, 415, 22, 13, Sea);
            }

            var scrollGo = new GameObject("StudioHistoryScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(rcard, false);
            scrollGo.GetComponent<Image>().color = Color.clear;
            MenuStyle071.Place(scrollGo.GetComponent<RectTransform>(), 14, 130, 415, 60);

            var hboxGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            hboxGo.transform.SetParent(scrollGo.transform, false);
            var hboxRt = hboxGo.GetComponent<RectTransform>();
            hboxRt.anchorMin = new Vector2(0f, 1f);
            hboxRt.anchorMax = new Vector2(1f, 1f);
            hboxRt.pivot = new Vector2(0.5f, 1f);
            hboxRt.sizeDelta = Vector2.zero;
            var hvlg = hboxGo.GetComponent<VerticalLayoutGroup>();
            hvlg.spacing = 3f;
            hvlg.childControlWidth = true;
            hvlg.childControlHeight = false;
            hvlg.childForceExpandWidth = true;
            hvlg.childForceExpandHeight = false;
            hboxGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var hsr = scrollGo.GetComponent<ScrollRect>();
            hsr.content = hboxRt;
            hsr.horizontal = false;
            hsr.vertical = true;
            hsr.movementType = ScrollRect.MovementType.Clamped;

            var hist = snap.GetList("history");
            for (int idx = hist.Count - 1; idx >= 0; idx--)
            {
                if (!(hist[idx] is Dictionary<string, object> h)) continue;
                int hScore = h.GetInt("score", 0);
                string dLbl = h.GetString("decision", "") == "polish" ? sc.Tx("Cila", "Polish") : sc.Tx("Hemen", "Rush");
                int bugsRem = h.GetDict("breakdown").GetInt("bugs_remaining", 0);
                var row = UiHelpers.CreateLabel($"StudioHist_{idx}", hboxRt,
                    string.Format(sc.Tx("G{0} · {1} · {2} · {3}/100 (bug {4})", "D{0} · {1} · {2} · {3}/100 (bugs {4})"),
                        h.GetInt("day", 1), ProductName(sc, h.GetString("product", "")), dLbl, hScore, bugsRem), 12);
                row.color = ScoreColor(hScore);
                row.rectTransform.sizeDelta = new Vector2(400f, 18f);
            }

            UpdatePreviewWidgets(sc, p, d);
        }
    }
}
