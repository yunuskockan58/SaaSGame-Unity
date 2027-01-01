using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Office;

namespace SaaSGame.UI
{
    /// <summary>The short launch of a smaller version: the team reacts and a card tells how it went and who joined from the waiting list.</summary>
    public sealed class ReleaseNews
    {
        public const string Panel = "ReleaseNewsOverlay";
        private Dictionary<string, object> _book, _report;
        private int _seen;

        public bool Active => _report != null;

        private static Dictionary<string, object> Latest(Menu080 sc)
            => sc.Sim.State.GetDict("product_studio").GetList("history").LastOrDefault() as Dictionary<string, object>;

        /// <summary>Opens once for a version that went live overnight. A loaded game does not repeat old news.</summary>
        public bool Offer(Menu080 sc)
        {
            var book = sc.Sim.State.GetDict("product_studio");
            if (book.Count == 0) return false;
            var seq = book.GetInt("seq", 0);
            if (!ReferenceEquals(book, _book))
            {
                _book = book;
                _seen = seq;
                return false;
            }
            if (seq <= _seen || (sc.Stage != "play" && sc.Stage != "company") || sc.Building || sc.LaunchPending() || sc.EventPending()) return false;
            Show(sc);
            return Active;
        }

        public void Show(Menu080 sc)
        {
            _book = sc.Sim.State.GetDict("product_studio");
            _seen = _book.GetInt("seq", 0);
            _report = Latest(sc);
            if (_report == null) return;
            var score = _report.GetInt("score", 0);
            var act = score >= 80 ? CrewAct.Cheer : score >= 55 ? CrewAct.Think : CrewAct.HoldHead;
            FounderGesture.Play(sc.FounderMesh, act, 3f);
            if (sc.Crew != null && sc.Crew.gameObject.activeInHierarchy)
                foreach (var actor in sc.Crew.Actors.Where(a => a != null && a.gameObject.activeInHierarchy)) actor.Begin(act, 3f);
            sc.OfficeAudioRef?.Cue(score >= 55 ? "payment" : "fault");
            sc.Refresh();
        }

        public void Forget() => _report = null;

        public void Close(Menu080 sc, bool toLeads = false)
        {
            if (!Active) return;
            _report = null;
            if (toLeads) sc.ManagementMenu.OpenRoute(sc, "subscribers");
            else sc.Refresh();
        }

        public void Keys(Menu080 sc)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)) Close(sc);
        }

        public void Draw(Menu080 sc)
        {
            if (sc.Paper == null) return;
            var r = _report;
            var pid = r.GetString("product", "booking");
            var score = r.GetInt("score", 0);
            var guard = UiHelpers.CreatePanel(Panel, sc.Paper, MenuStyle071.Hex("#1F243040"));
            MenuStyle071.Place(guard, 0, 0, 1280, 720);
            var recovered = r.GetDict("recovered");
            var extra = recovered.Count > 0 || score < Comeback.Low ? 70 : 0;
            var card = MenuStyle071.Surface(guard, 340, 372 - extra, 600, 290 + extra);
            card.name = "ReleaseNewsCard";
            TextMeshProUGUI Line(string id, string text, float x, float y, float w, float h, int size, Color color)
            {
                var label = sc.ManagementMenu.BoardLine(sc, card, id, text, x, y, w, h, size, color);
                label.raycastTarget = false;
                return label;
            }

            var left = pid == "booking" && ProductSetup.Logo(sc, card, 24, 20, 52) ? 92 : 24;
            Line("NewsTitle", string.Format(sc.Tx("{0}: yeni sürüm yayında", "{0}: new version is live"), ProductPortfolioPanel.NameOf(sc, pid)), left, 18, 380, 32, 22, MenuStyle071.Ink);
            Line("NewsQuote", ProductStudioPanel.Why(sc, pid, r), left, 50, 380, 26, 15, MenuStyle071.Muted);
            var points = Line("NewsScore", $"{score}/100", 470, 20, 106, 50, 28, ProductStudioPanel.ScoreColor(score));
            points.alignment = TextAlignmentOptions.Right;

            var box = MenuStyle071.Surface(card, 24, 92, 552, 70, MenuStyle071.WorkInset);
            var waiting = r.GetInt("waiting", 0);
            var joined = r.GetInt("wait_leads", 0);
            var eager = ReleasePlan.Eager(waiting, score);
            // Leads take no server room until accepted, so the room now is still the room at release.
            var full = joined >= Mathf.Max(0, ReleasePlan.Room(sc.Sim.State, pid) - r.GetInt("demand_bonus", 0));
            var (head, more) = waiting == 0 ? (sc.Tx("Bekleme listesi boştu", "The waiting list was empty"), sc.Tx("Yayını birkaç gün sonraya koyarsan ilgilenenler birikir.", "Plan a release a few days ahead and interest builds up."))
                : eager == 0 ? (string.Format(sc.Tx("Listede {0} kişi vardı, kimse katılmadı", "{0} were waiting, nobody joined"), waiting), sc.Tx("Sürümü görünce vazgeçtiler. Önce ne istediklerini sor.", "They changed their minds. Ask what they want first."))
                : (string.Format(sc.Tx("Listede {0} kişi vardı, {1} tanesi katılmak istiyor", "{0} were waiting, {1} want to join"), waiting, eager),
                    joined == eager ? string.Format(sc.Tx("Hepsi başvurdu. Sırada kalan: {0} kişi.", "All of them applied. Still in line: {0}."), ReleasePlan.Stay(waiting, eager, joined))
                    : full ? string.Format(sc.Tx("Sunucuda yer az: listeden giren {0}, sırada bekleyen {1}.", "Servers are short of room: {0} from the list got in, {1} wait."), joined, eager - joined)
                    : string.Format(sc.Tx("Bugün satış kapalı: listeden giren {0}, sırada bekleyen {1}.", "Sales are closed today: {0} from the list got in, {1} wait."), joined, eager - joined));
            void Inside(string id, string text, float y, int size, Color color) => sc.ManagementMenu.BoardLine(sc, box, id, text, 16, y, 520, 27, size, color).raycastTarget = false;
            Inside("NewsLine", head, 8, 17, MenuStyle071.Ink);
            Inside("NewsLineMore", more, 36, 14, MenuStyle071.Muted);

            var leads = r.GetInt("leads_added", 0);
            Line("NewsNumbers", string.Format(sc.Tx("Yeni başvuru +{0}   ·   Destek talebi +{1}   ·   Güven {2:+0;-0;0}", "New leads +{0}   ·   Support requests +{1}   ·   Trust {2:+0;-0;0}"),
                leads, r.GetInt("queue_added", 0), r.GetInt("trust_delta", 0)), 24, 172 + extra, 552, 28, 16, MenuStyle071.Ink);
            if (leads > 0) Line("NewsToday", sc.Tx("Başvuranlar bugün cevap bekliyor.", "The new leads expect an answer today."), 24, 198 + extra, 552, 24, 14, MenuStyle071.Gold);
            if (extra > 0)
            {
                var won = recovered.Count > 0;
                var strip = MenuStyle071.Surface(card, 24, 170, 552, 62, MenuStyle071.Hex(won ? "#E2F3E7" : "#FBEBD9"));
                strip.name = "NewsComeback";
                sc.ManagementMenu.BoardLine(sc, strip, "NewsComebackTitle", won
                    ? string.Format(sc.Tx("Toparlandın!  {0} → {1}", "You made a comeback!  {0} → {1}"), recovered.GetInt("score", 0), score)
                    : string.Format(sc.Tx("Toparlanma hedefi: {0} iş günü içinde en az {1} puan al", "Comeback goal: score at least {1} within {0} working days"), Comeback.Days, Comeback.Target), 16, 5, 520, 27, 16, won ? MenuStyle071.Lime : MenuStyle071.Gold).raycastTarget = false;
                sc.ManagementMenu.BoardLine(sc, strip, "NewsComebackText", won
                    ? string.Format(sc.Tx("Ek olarak güven +{0}, memnuniyet +{1}, {2} destek talebi kapandı.", "On top: trust +{0}, satisfaction +{1}, {2} support requests closed."), Comeback.Trust, Comeback.Satisfaction, recovered.GetInt("tickets", 0))
                    : sc.Tx("Kızgın müşteriler kendileri arıyor: bu sürede görüşmeler saat harcamaz.", "Unhappy customers call you: talks cost no hours meanwhile."), 16, 32, 520, 24, 14, MenuStyle071.Ink).raycastTarget = false;
            }
            var failed = score < Comeback.Low;
            var split = failed || leads > 0;
            sc.Btn("NewsClose", sc.Tx("Ofise dön", "Back to the office"), () => Close(sc), 24, 226 + extra, split ? 264 : 552, 48, !split, card);
            if (failed) sc.Btn("NewsRecover", sc.Tx("Toparlanmaya başla", "Start the comeback"), () => { _report = null; ProductStudioPanel.OpenFor(sc, pid); }, 300, 226 + extra, 276, 48, true, card);
            else if (leads > 0) sc.Btn("NewsLeads", sc.Tx("Başvurulara bak", "See the leads"), () => Close(sc, true), 300, 226 + extra, 276, 48, true, card);
        }
    }
}
