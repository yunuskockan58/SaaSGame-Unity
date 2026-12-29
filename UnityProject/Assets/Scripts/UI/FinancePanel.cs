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
    /// Cash flow, daily burn, runway, obligations, insolvency alerts, and event decision history
    /// inside Management -> Finance.
    /// </summary>
    public static class FinancePanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color Teal = Hex("#14532D");
        public static readonly Color Red = Hex("#881337");

        private static bool _showZeroFinance;

        public static readonly Dictionary<string, string[]> EventNames = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["wave"] = new[] { "Ağ yoğunluğu", "Network traffic surge" },
            ["traffic"] = new[] { "Trafik dalgası", "Traffic surge" },
            ["audit"] = new[] { "Yedek denetimi", "Backup audit" },
            ["hardware"] = new[] { "Donanım fırsatı", "Hardware offer" },
            ["rival"] = new[] { "BulutHan kampanyası", "BulutHan campaign" },
            ["energy"] = new[] { "Enerji tarifesi", "Energy tariff" },
            ["community"] = new[] { "Topluluk daveti", "Community invite" },
        };

        public static readonly Dictionary<string, string[]> EventChoices = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["shielded"] = new[] { "Ağ kalkanı korudu", "Shield absorbed traffic" },
            ["intervene"] = new[] { "Ağ uzmanı müdahale etti", "Network specialist intervened" },
            ["exposed"] = new[] { "Korumasız yoğunluk", "Unprotected surge" },
            ["rent"] = new[] { "Kapasite kiralandı", "Rented capacity" },
            ["team"] = new[] { "Ekip karşıladı", "Handled in-house" },
            ["expert"] = new[] { "Uzman optimizasyonu", "Expert optimization" },
            ["pass"] = new[] { "Denetim geçildi", "Passed audit" },
            ["prepare"] = new[] { "Yedek hazırlandı", "Prepared backup" },
            ["defer"] = new[] { "Ertelendi", "Deferred" },
            ["buy"] = new[] { "Parça depoya alındı", "Purchased for inventory" },
            ["skip"] = new[] { "Teklif geçildi", "Skipped offer" },
            ["loyalty"] = new[] { "Sadakat jesti", "Loyalty gesture" },
            ["hold"] = new[] { "Mevcut düzen", "Stayed the course" },
            ["pay"] = new[] { "Fark ödendi", "Paid difference" },
            ["save"] = new[] { "Tasarruf modu", "Power saving" },
            ["speak"] = new[] { "Konuşma yapıldı", "Gave talk" },
            ["focus"] = new[] { "Ofiste kalındı", "Stayed in office" },
        };

        public static TextMeshProUGUI Line(
            Menu080 sc,
            Transform p,
            string id,
            string caption,
            float x,
            float y,
            float w,
            float h,
            int px,
            Color color,
            bool right = false)
        {
            var label = sc.ManagementMenu.BoardLine(sc, p, id, caption, x, y, w, h, px, color);
            if (label != null && right) label.alignment = TextAlignmentOptions.Right;
            return label;
        }

        public static string SignedCash(int value) => (value < 0 ? "−" : (value > 0 ? "+" : "")) + $"${Math.Abs(value)}";

        public static string Money(double n) => Math.Abs(n - Math.Round(n)) < 1e-4 ? $"${Math.Round(n):0}" : $"${n:0.00}";

        public static void Draw(Menu080 sc, Transform rows)
        {
            if (sc == null || rows == null) return;
            var s = sc.Sim.State;
            EventHistory(sc, rows);

            var macroSnap = MacroEconomy.Snapshot(s);
            var crisisSnap = CrisisDirector.Snapshot(s);
            var insolvSnap = InsolvencyTracker.Snapshot(s);

            if (insolvSnap.GetBool("active", false) || insolvSnap.GetBool("just_recovered", false))
                DrawInsolvencyCard(sc, rows, insolvSnap);

            if (!macroSnap.GetBool("is_normal", true) || macroSnap.GetBool("forecast_active", false) || crisisSnap.GetBool("has_active", false))
            {
                bool hasCrisis = crisisSnap.GetBool("has_active", false);
                var mcWrap = new GameObject("FinanceMacroCrisisWrap", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
                mcWrap.SetParent(rows, false);
                var le = mcWrap.GetComponent<LayoutElement>();
                le.preferredHeight = hasCrisis ? 98f : 72f;
                le.minHeight = le.preferredHeight;
                mcWrap.sizeDelta = new Vector2(866f, le.preferredHeight);
                CrisisBanner.DrawInlineCard(sc, mcWrap, 0, 0, 866);
            }

            var h = FinanceSummary.Health(s);
            var wrap = new GameObject("FinanceHealth", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            wrap.SetParent(rows, false);
            var wrapLe = wrap.GetComponent<LayoutElement>();
            wrapLe.preferredHeight = 526f;
            wrapLe.minHeight = 526f;
            wrap.sizeDelta = new Vector2(866f, 526f);

            int debt = h.GetInt("debt", 0);
            string alert = h.GetString("alert", "");
            int runway = h.GetInt("runway", -1);
            int wages = h.GetInt("wages", 0);
            int fixedCost = h.GetInt("fixed", 0);
            int licenses = h.GetInt("licenses", 0);
            int protection = h.GetInt("protection", 0);
            int burn = h.GetInt("burn", 0);
            int plantPower = h.GetInt("plant_power", 0);
            int loanDaily = h.GetInt("loan_daily", 0);
            double energyMult = h.GetDouble("energy_multiplier", 1.0);
            var cal = CalendarLedger.Summary(s);

            Color alertColor = debt > 0 ? Red : (!string.IsNullOrEmpty(alert) ? MenuStyle071.Gold : MenuStyle071.Lime);
            string days = runway < 0
                ? sc.Tx("Güvenli", "Safe")
                : string.Format(sc.Tx("{0} iş günü", runway == 1 ? "{0} workday" : "{0} workdays"), runway);

            string burnHint = string.Format(sc.Tx("Bordro ${0} + ${1} (${2}/30)", "Payroll ${0} + ${1} (${2}/30)"), wages, fixedCost, cal.GetInt("fixed_monthly", 0));
            if (licenses > 0)
                burnHint = string.Format(sc.Tx("Bordro ${0} · Ofis ${1} · Lisans ${2}", "Wages ${0} · Office ${1} · Licenses ${2}"), wages, fixedCost, licenses);
            if (protection > 0)
                burnHint = string.Format(sc.Tx("Temel ${0} · Altyapı ${1}", "Baseline ${0} · Resilience ${1}"), burn - protection, protection);
            if (plantPower > 0)
            {
                burnHint = string.Format(sc.Tx("Diğer ${0} · Sistem odası ${1}", "Other ${0} · Server room ${1}"), burn - plantPower, plantPower);
                if (energyMult > 1.0)
                    burnHint += string.Format(sc.Tx(" (×{0:F2} şok)", " (×{0:F2} shock)"), energyMult);
            }
            if (loanDaily > 0)
                burnHint = string.Format(sc.Tx("Diğer ${0} · Kredi taksiti ${1}", "Other ${0} · Loan payment ${1}"), burn - loanDaily, loanDaily);
            if (cal.GetInt("wing_monthly", 0) > 0)
                burnHint = sc.Tx("Ofis sabit gideri", "Fixed office costs") + " " + Money(fixedCost) + sc.Tx("/gün", "/day");

            var columns = new (string Id, string Title, string Value, string Hint, Color Bg)[]
            {
                ("CashFree", sc.Tx("Kullanılabilir nakit", "Available cash"), $"${h.GetInt("free", 0)}",
                    string.Format(sc.Tx("Borç ${0}  ·  Ürün için ayrılan ${1}", "Debt ${0}  ·  Reserved for product ${1}"), debt, h.GetInt("reserve", 0)), Card),
                ("CashBurn", sc.Tx("Günlük sabit gider", "Daily burn"), Money(burn), burnHint, Card),
                ("CashRunway", sc.Tx("Tahmini nakit ömrü", "Estimated runway"), days, sc.Tx("Yeni gelir olmadan", "Without new income"),
                    string.IsNullOrEmpty(alert) ? Hex("#CBE3D4") : Hex("#EBD2D2")),
            };

            for (int i = 0; i < columns.Length; i++)
            {
                var c = columns[i];
                var tile = MenuStyle071.Surface(wrap, i * 292, 0, 282, 98, c.Bg);
                Line(sc, tile, c.Id + "Title", c.Title, 15, 6, 253, 23, 15, Teal);
                Line(sc, tile, c.Id, c.Value, 15, 28, 253, 39, 26, i == 2 ? alertColor : MenuStyle071.Ink);
                Line(sc, tile, c.Id + "Hint", c.Hint, 15, 67, 253, 23, 14, MenuStyle071.Muted);
            }

            var due = MenuStyle071.Surface(wrap, 0, 370, 866, 74, Card);
            due.name = "CashObligations";
            string amounts = string.Format(
                sc.Tx("Ödenmemiş maaş  ${0}     ·     Takvim borcu  ${1}", "Unpaid wages  ${0}     ·     Calendar debt  ${1}"),
                h.GetInt("wages_due", 0), h.GetInt("calendar_due", 0));
            Line(sc, due, "CashDebt", amounts, 16, 7, 525, 26, 17, debt > 0 ? Red : MenuStyle071.Ink);
            Line(sc, due, "CashTotalPaid", string.Format(sc.Tx("Toplam ödenen bordro  ${0}", "Total payroll paid  ${0}"), sc.Sim.PayrollPaid), 554, 7, 295, 26, 16, Teal, true);

            int slaDue = h.GetInt("sla_due", 0);
            int powerDue = h.GetInt("power_due", 0);
            int scenarioMonthly = h.GetInt("scenario_monthly", 0);
            int loanOverdue = h.GetInt("loan_overdue", 0);
            bool loanDefault = h.GetBool("loan_default", false);
            int prepaidDue = h.GetInt("prepaid_due", 0);
            int prepaidLiability = h.GetInt("prepaid_liability", 0);
            int taxDue = h.GetInt("tax_due", 0);

            string hint = string.Format(
                sc.Tx("Tahsilatta önce maaş borcu, sonra takvim borcu ödenir. Aylık giderin günlük payı ${0}.",
                      "Receipts settle wages first, then calendar debt. The monthly bill averages ${0} per day."),
                fixedCost);
            if (cal.GetInt("wing_monthly", 0) > 0)
                hint = string.Format(
                    sc.Tx("Tahsilatta önce maaş borcu, sonra takvim borcu ödenir. Günlük sabit gider payı: {0}.",
                          "Receipts settle wages first, then calendar debt. Daily share of fixed costs: {0}."),
                    Money(fixedCost));
            if (slaDue > 0)
                hint = string.Format(sc.Tx("Bekleyen SLA telafisi: ${0} · Nakit akışına yalnızca ödenen telafi yazılır.", "Outstanding SLA credits: ${0} · Cash flow includes only refunds actually paid."), slaDue);
            if (powerDue > 0)
                hint = string.Format(sc.Tx("Bekleyen: sistem odası ${0} · SLA ${1}. Nakit akışı yalnızca ödenen tutarları içerir.", "Outstanding: server room ${0} · SLA ${1}. Cash flow shows only amounts actually paid."), powerDue, slaDue);
            if (scenarioMonthly > 0 && slaDue == 0 && powerDue == 0)
                hint = string.Format(sc.Tx("Aylık ofis ${0} + hızlandırıcı raporlaması ${1} = ${2}/ay", "Monthly office ${0} + accelerator reporting ${1} = ${2}/month"),
                    cal.GetInt("fixed_monthly", 0) - scenarioMonthly, scenarioMonthly, cal.GetInt("fixed_monthly", 0));
            if (loanOverdue > 0)
                hint = string.Format(sc.Tx("Gecikmiş kredi borcu: ${0} · Genişletme ve Kurumsal kampanya kilitli.", "Overdue loan debt: ${0} · Expansion & Enterprise campaign locked."), loanOverdue);
            else if (loanDefault)
                hint = sc.Tx("Kredi temerrüdü aktif · Yeni kredi, genişletme ve Kurumsal kampanya kilitli.", "Loan default active · New loans, expansion & Enterprise campaign locked.");
            if (prepaidDue > 0)
                hint = string.Format(sc.Tx("Bekleyen peşin iade borcu: ${0} · Olası peşin yükümlülük: ${1}.", "Unpaid prepaid refund debt: ${0} · Potential prepaid liability: ${1}."), prepaidDue, prepaidLiability);
            else if (prepaidLiability > 0 && loanOverdue == 0 && !loanDefault)
                hint = string.Format(sc.Tx("Aktif peşin sözleşme yükümlülüğü / olası iade riski: ${0}.", "Active prepaid contract liability / refund risk: ${0}."), prepaidLiability);
            if (taxDue > 0)
                hint = string.Format(sc.Tx("Ödenmemiş kurumlar vergisi borcu: ${0} · Sonraki kapanışlarda tahsil edilir.", "Unpaid corporate tax due: ${0} · Collected at future closes."), taxDue);

            bool dangerHint = slaDue > 0 || powerDue > 0 || loanOverdue > 0 || prepaidDue > 0 || taxDue > 0 || loanDefault;
            Line(sc, due, "CashPriority", hint, 16, 36, 832, 27, 15, dangerHint ? Red : MenuStyle071.Muted);
            Line(sc, wrap, "FinanceDetails", sc.Tx("↓   Hesap ayrıntıları", "↓   Account details"), 12, 456, 560, 32, 16, Teal);

            if (cal.GetInt("wing_monthly", 0) > 0)
            {
                int rent = cal.GetInt("rent", 0);
                int wingMonthly = cal.GetInt("wing_monthly", 0);
                Line(sc, wrap, "FinanceExpansionRent",
                    string.Format(sc.Tx("Ana kira {0} + kanatlar {1} = {2}/ay · İşletme {3}", "Base rent {0} + wings {1} = {2}/month · Operations {3}"),
                        Money(rent - wingMonthly), Money(wingMonthly), Money(rent), Money(cal.GetInt("operating", 0))),
                    12, 442, 830, 28, 17, Teal);
            }
            else if (cal.GetBool("empty_lot", false))
            {
                int m2 = cal.GetInt("built_m2", 0);
                int rateM2 = cal.GetInt("area_rate_per_m2", 2);
                Line(sc, wrap, "FinanceExpansionRent",
                    string.Format(sc.Tx("Ofis Alan Gideri ({0} m² × ${1}) = ${2}/ay · İşletme {3}", "Office Area Cost ({0} m² × ${1}) = ${2}/mo · Operations {3}"),
                        m2, rateM2, m2 * rateM2, Money(cal.GetInt("operating", 0))),
                    12, 442, 830, 28, 17, Teal);
            }

            ShowDay(sc, wrap, false);
        }

        public static void EventHistory(Menu080 sc, Transform rows)
        {
            var history = sc.Sim.State.GetDict("company_events").GetList("history");
            if (history.Count == 0) return;
            int count = Mathf.Min(6, history.Count);
            float cardH = 48f + count * 29f;
            var card = UiHelpers.CreatePanel("CompanyEventHistory", rows, Card);
            MenuStyle071.ApplyBoxBorder(card.gameObject, MenuStyle071.Border, false);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = cardH;
            le.minHeight = cardH;
            card.sizeDelta = new Vector2(866f, cardH);

            Line(sc, card, "EventHistoryTitle", sc.Tx("Son şirket kararları", "Recent company decisions"), 16, 6, 832, 33, 19, Teal);
            for (int i = 0; i < count; i++)
            {
                var rec = history[history.Count - 1 - i] as Dictionary<string, object> ?? new Dictionary<string, object>();
                string kind = rec.GetString("kind", "");
                string choice = rec.GetString("choice", "");
                var titlePair = EventNames.TryGetValue(kind, out var tp) ? tp : new[] { kind, kind };
                var actPair = EventChoices.TryGetValue(choice, out var ap) ? ap : new[] { choice, choice };
                string desc = string.Format(sc.Tx("Gün {0}", "Day {0}"), rec.GetInt("day", 1))
                    + "    " + sc.Tx(titlePair[0], titlePair[1])
                    + "    ·    " + sc.Tx(actPair[0], actPair[1]);
                int cash = rec.GetInt("cash", 0);
                Line(sc, card, $"EventDecision{i}", desc, 16, 44 + i * 29, 722, 26, 16, MenuStyle071.Ink);
                Line(sc, card, $"EventDelta{i}", SignedCash(cash), 740, 44 + i * 29, 105, 26, 16, cash >= 0 ? Teal : MenuStyle071.Gold, true);
            }
        }

        private static void ToggleZeroRows(Menu080 sc, RectTransform wrap, bool previous)
        {
            _showZeroFinance = !_showZeroFinance;
            ShowDay(sc, wrap, previous);
        }

        public static void ShowDay(Menu080 sc, RectTransform wrap, bool previous)
        {
            if (sc == null || wrap == null) return;
            var old = wrap.Find("CashFlow");
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);

            var panel = MenuStyle071.Surface(wrap, 0, 108, 866, 300, Card);
            panel.name = "CashFlow";
            var f = FinanceSummary.Day(sc.Sim.State, previous);
            var entries = f.GetDict("entries");

            string heading = string.Format(sc.Tx("Gün {0}  ·  Nakit akışı", "Day {0}  ·  Cash flow"), f.GetInt("day", 1));
            if (f.GetBool("partial", false))
                heading += sc.Tx("  ·  Eski kayıt yüklendikten sonra", "  ·  Since loading legacy save");
            Line(sc, panel, "FlowTitle", heading, 16, 6, 537, 32, 19, MenuStyle071.Ink);

            if (sc.Sim.State.GetDict("cash_days").ContainsKey("previous"))
            {
                string caption = previous ? sc.Tx("Bugüne dön", "Show today") : sc.Tx("Son kapanışı göster", "Show last close");
                var b = sc.Btn("FlowToggle", caption, () => ShowDay(sc, wrap, !previous), 632, 5, 217, 33, false, panel);
                var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 15; }
            }

            var cells = new (string Key, string Label)[]
            {
                ("consulting", sc.Tx("Danışmanlık", "Consulting")),
                ("subscriptions", sc.Tx("Abonelikler", "Subscriptions")),
                ("resale", sc.Tx("İkinci el satış", "Resale")),
                ("payroll", sc.Tx("Ödenen maaş", "Wages paid")),
                ("equipment", sc.Tx("Ofis ve ekipman", "Office & equipment")),
                ("staff", sc.Tx("İşe alım ve tazminat", "Hiring & severance")),
                ("product", sc.Tx("Ürün ve altyapı", "Product & services")),
                ("calendar", sc.Tx("Kira ve işletme", "Rent & operations")),
                ("cancel", sc.Tx("İptal", "Cancellation")),
                ("cover", sc.Tx("Nöbet", "On-call cover")),
                ("overtime", sc.Tx("Fazla mesai", "Overtime")),
                ("managed_db", sc.Tx("Yönetilen DB geliri", "Managed DB revenue")),
                ("license_cost", sc.Tx("Altyapı lisans gideri", "Infrastructure license")),
                ("sla_credit", sc.Tx("SLA telafisi", "SLA credits")),
                ("region_cost", sc.Tx("Trafik dağıtımı / bölge", "Traffic failover / region")),
                ("shield_cost", sc.Tx("Ağ koruma gideri", "Traffic Shield")),
                ("marketing_cost", sc.Tx("Pazarlama Gideri", "Marketing Expense")),
                ("cloud_burst", sc.Tx("Dış kapasite kirası", "Cloud burst rental")),
                ("plant_power", sc.Tx("Sistem odası güç/soğutma", "Server room power/cooling")),
                ("portfolio_income", sc.Tx("Ürün abonelik geliri", "Product subscriptions")),
                ("portfolio_setup", sc.Tx("Ürün kurulum gideri", "Product setup")),
                ("vps_income", sc.Tx("VPS / IaaS geliri", "VPS / IaaS income")),
                ("loan_disbursement", sc.Tx("Kredi kullanımı", "Loan proceeds")),
                ("loan_payment", sc.Tx("Kredi taksiti", "Loan payment")),
                ("loan_fee", sc.Tx("Kredi dosya ücreti", "Loan fee")),
                ("prepaid_income", sc.Tx("Peşin sözleşme geliri", "Prepaid contract income")),
                ("prepaid_refund", sc.Tx("Peşin sözleşme iadesi", "Prepaid contract refund")),
                ("maintenance_cost", sc.Tx("Bakım ve tamir gideri", "Maintenance & repairs")),
                ("fair_cost", sc.Tx("Fuar katılım gideri", "Annual fair costs")),
                ("tech_upgrade", sc.Tx("Teknoloji geçişi", "Tech upgrades")),
                ("studio_cost", sc.Tx("Ürün stüdyosu gideri", "Product studio costs")),
                ("tax_cost", sc.Tx("Kurumlar vergisi", "Corporate tax")),
            };

            var visible = new List<(string Key, string Label)>();
            for (int i = 0; i < cells.Length; i++)
            {
                if (_showZeroFinance || entries.GetInt(cells[i].Key, 0) != 0)
                    visible.Add(cells[i]);
            }

            int rowsPerCol = Mathf.Max(1, Mathf.CeilToInt(visible.Count / 3f));
            if (visible.Count == 0)
            {
                Line(sc, panel, "FlowEmpty", sc.Tx("Henüz nakit hareketi yok.", "No cash movements yet."), 16, 44, 400, 20, 13, MenuStyle071.Muted);
            }
            else
            {
                for (int i = 0; i < visible.Count; i++)
                {
                    int x = 16 + (i / rowsPerCol) * 282;
                    int y = 42 + (i % rowsPerCol) * 19;
                    string key = visible[i].Key;
                    int value = entries.GetInt(key, 0);
                    bool positive = FinanceSummary.Income.Contains(key);
                    string signed = value == 0 ? "$0" : (positive ? $"+${value}" : $"−${value}");
                    int labelW = key == "plant_power" ? 198
                        : (key == "prepaid_income" || key == "prepaid_refund" || key == "maintenance_cost" || key == "fair_cost" || key == "tech_upgrade" || key == "studio_cost" || key == "tax_cost") ? 184
                        : 173;
                    Line(sc, panel, key + "Label", visible[i].Label, x, y, labelW, 19, 13, MenuStyle071.Muted);
                    Line(sc, panel, key + "Amount", signed, x + labelW + 2, y, 265 - labelW, 19, 13,
                        value == 0 ? MenuStyle071.Ink : (positive ? MenuStyle071.Lime : MenuStyle071.Gold), true);
                }
            }

            int gridH = rowsPerCol * 19 + 8;
            int eventIncome = entries.GetInt("event_income", 0);
            int eventCost = entries.GetInt("event_cost", 0);
            int crisisCost = entries.GetInt("crisis_mitigation", 0);
            int eventBand = (eventIncome != 0 || eventCost != 0 || crisisCost != 0) ? 28 : 0;
            int eventY = 42 + gridH;
            if (eventBand != 0)
            {
                if (crisisCost > 0 && eventIncome == 0)
                    Line(sc, panel, "FlowCrisisCost", sc.Tx("Kriz önlemi", "Crisis mitigation") + " " + SignedCash(-crisisCost), 16, eventY, 410, 24, 15, Red);
                else
                    Line(sc, panel, "FlowEventIncome", sc.Tx("Olay geliri", "Event income") + " " + SignedCash(eventIncome), 16, eventY, 410, 24, 15, Teal);
                int rightCost = eventCost + (eventIncome > 0 ? crisisCost : 0);
                string rightLbl = (crisisCost > 0 && eventIncome > 0) ? sc.Tx("Olay / Kriz gideri", "Event / Crisis cost") : sc.Tx("Olay gideri", "Event expense");
                Line(sc, panel, "FlowEventCost", rightLbl + " " + SignedCash(-rightCost), 438, eventY, 410, 24, 15, MenuStyle071.Gold);
            }

            int barY = 46 + gridH + eventBand;
            var bar = MenuStyle071.Surface(panel, 9, barY, 848, 36, MenuStyle071.WorkInset);
            Line(sc, bar, "FlowIncome", string.Format(sc.Tx("Gelir  {0}", "Income  {0}"), SignedCash(f.GetInt("income", 0))), 12, 3, 224, 32, 17, Teal);
            Line(sc, bar, "FlowCost", string.Format(sc.Tx("Gider  {0}", "Costs  {0}"), SignedCash(-f.GetInt("cost", 0))), 270, 3, 210, 32, 17, MenuStyle071.Gold);
            int net = f.GetInt("net", 0);
            Line(sc, bar, "FlowNet", string.Format(sc.Tx("Net nakit akışı  {0}", "Net cash flow  {0}"), SignedCash(net)), 489, 2, 341, 34, 20, net < 0 ? Red : MenuStyle071.Lime, true);

            string toggleLbl = _showZeroFinance ? sc.Tx("$0 kalemlerini gizle", "Hide $0 items") : sc.Tx("Tüm kalemleri göster ($0 dahil)", "Show all items (incl. $0)");
            var zbtn = sc.Btn("ShowZeroFinanceToggle", toggleLbl, () => ToggleZeroRows(sc, wrap, previous), 16, barY + 42, 296, 28, false, panel);
            var ztmp = zbtn.GetComponentInChildren<TextMeshProUGUI>();
            if (ztmp != null) { ztmp.alignment = TextAlignmentOptions.Center; ztmp.fontSize = 13; }
            MenuStyle071.Place(zbtn.GetComponent<RectTransform>(), 16, barY + 42, 296, 28);

            float panelH = barY + 76f;
            panel.sizeDelta = new Vector2(866f, panelH);

            float baseY = 108f + panelH;
            var ob = wrap.Find("CashObligations") as RectTransform;
            var det = wrap.Find("FinanceDetails") as RectTransform;
            var expRent = wrap.Find("FinanceExpansionRent") as RectTransform;
            if (ob != null) ob.anchoredPosition = new Vector2(ob.anchoredPosition.x, -(baseY + 4f));
            float wrapH;
            if (expRent != null)
            {
                expRent.anchoredPosition = new Vector2(expRent.anchoredPosition.x, -(baseY + 77f));
                if (det != null) det.anchoredPosition = new Vector2(det.anchoredPosition.x, -(baseY + 108f));
                wrapH = baseY + 154f;
            }
            else
            {
                if (det != null) det.anchoredPosition = new Vector2(det.anchoredPosition.x, -(baseY + 90f));
                wrapH = baseY + 138f;
            }
            wrap.sizeDelta = new Vector2(866f, wrapH);
            var le = wrap.GetComponent<LayoutElement>();
            if (le != null) { le.preferredHeight = wrapH; le.minHeight = wrapH; }
        }

        public static void Pulse(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            var s = sc.Sim.State;
            if (!s.GetDict("cash_days").ContainsKey("previous") || s.GetDict("office").GetDouble("minute", 0) >= 600 || sc.Quick.Active() || !string.IsNullOrEmpty(sc.ConfirmAction))
                return;

            var day = FinanceSummary.Day(s, true);
            var panel = MenuStyle071.Surface(sc.Paper, 353, sc.Sim.Phase == 4 ? 489 : 529, 884, 45, Hex("#D8E0EAF5"));
            panel.name = "DayPulse";
            panel.GetComponent<Image>().raycastTarget = false;

            string heading = string.Format(sc.Tx("Gün {0}", "Day {0}"), day.GetInt("day", 1));
            if (day.GetBool("partial", false)) heading += sc.Tx(" (kısmi)", " (partial)");
            int wages = day.GetDict("entries").GetInt("payroll", 0);
            int net = day.GetInt("net", 0);
            string text = string.Format(
                sc.Tx("Gelir ${0}   ·   Maaş ${1}   ·   Diğer gider ${2}   ·   Net {3}",
                      "Income ${0}   ·   Wages ${1}   ·   Other costs ${2}   ·   Net {3}"),
                day.GetInt("income", 0), wages, day.GetInt("cost", 0) - wages, SignedCash(net));
            Line(sc, panel, "DayPulseText", heading + "    /    " + text, 16, 6, 852, 33, 17, net >= 0 ? MenuStyle071.Lime : MenuStyle071.Gold);
        }

        private static void DrawInsolvencyCard(Menu080 sc, Transform rows, Dictionary<string, object> snap)
        {
            string stage = snap.GetString("stage", "");
            bool recovered = snap.GetBool("just_recovered", false);
            var warned = snap.GetList("warned_names");

            Color accent = recovered ? MenuStyle071.Lime : (stage == "yellow" ? MenuStyle071.Gold : (stage == "orange" ? Hex("#f4a261") : Red));
            Color bg = recovered ? Hex("#CBE3D4") : (stage == "yellow" ? Hex("#E8DEC1") : Hex("#EBD2D2"));
            float h = warned.Count > 0 ? 96f : 74f;

            var card = UiHelpers.CreatePanel("FinanceInsolvencyCard", rows, bg);
            MenuStyle071.ApplyBoxBorder(card.gameObject, accent, false);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            card.sizeDelta = new Vector2(866f, h);

            string title;
            string detailTxt;
            if (recovered)
            {
                title = sc.Tx("Likidite toparlandı — konkordato süreci kapandı", "Liquidity restored — insolvency watch cleared");
                detailTxt = sc.Tx("2 ardışık iş günü pozitif net likidite sağlandı. Genişletme ve arsa kilitleri kaldırıldı.", "2 consecutive business days of positive net liquidity achieved. Expansion locks cleared.");
            }
            else
            {
                string stageLbl = stage == "yellow"
                    ? sc.Tx("Sarı Alarm · Likidite Uyarısı", "Yellow Alert · Liquidity Warning")
                    : (stage == "orange"
                        ? sc.Tx("Turuncu Alarm · Konkordato", "Orange Alert · Insolvency Watch")
                        : sc.Tx("Kırmızı Alarm · Son 5 İş Günü", "Red Alert · Final 5 Business Days"));
                title = $"{stageLbl}   ·   {sc.Tx("İş Günü", "Business Day")} {snap.GetInt("days_in_distress", 0)}/{snap.GetInt("max_days", 25)}";
                detailTxt = string.Format(
                    sc.Tx("Net likidite: {0} · Toparlanma: {1}/{2} iş günü (nakit ≥ borç)",
                          "Net liquidity: {0} · Recovery: {1}/{2} business days (cash ≥ debt)"),
                    SignedCash(snap.GetInt("net_liquidity", 0)),
                    snap.GetInt("recovery_streak", 0),
                    snap.GetInt("recovery_required", 2));
                if (snap.GetBool("expansion_locked", false))
                    detailTxt += sc.Tx(" · Genişletme kilitli", " · Expansion locked");
            }
            Line(sc, card, "InsolvencyTitle", title, 16, 8, 834, 26, 17, accent);
            Line(sc, card, "InsolvencyDetail", detailTxt, 16, 38, 834, 24, 14, MenuStyle071.Ink);
            if (warned.Count > 0)
            {
                var names = new List<string>(warned.Count);
                for (int i = 0; i < warned.Count; i++) names.Add(warned[i]?.ToString() ?? "");
                Line(sc, card, "InsolvencyResignWarn",
                    string.Format(sc.Tx("İstifa Eşiğinde: {0} (maaş borcu giderilmezse ayrılacak)", "Resignation Risk: {0} (will resign if wage arrears persist)"), string.Join(", ", names)),
                    16, 64, 834, 22, 14, Red);
            }
        }
    }
}
