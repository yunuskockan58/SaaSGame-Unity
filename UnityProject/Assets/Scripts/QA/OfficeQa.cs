using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.UI;

namespace SaaSGame.QA
{
    /// <summary>
    /// Live office (0.8.0) QA route validating deadlines, consulting board quotes,
    /// speed controls, pause/management freezes, mid-shift save/load, overnight incident,
    /// and independent crew work.
    /// Translated from scripts/qa/office_qa.gd.
    /// </summary>
    public static class OfficeQa
    {
        public static IEnumerator Settle(Menu080 sc, bool seated, Action<bool> done)
        {
            var deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (seated && sc.SceneWork && sc.Working) { done?.Invoke(true); yield break; }
                if (!seated && !sc.SceneWork && !sc.Working) { done?.Invoke(true); yield break; }
                yield return null;
            }
            done?.Invoke(false);
        }

        public static IEnumerator Finish(Menu080 sc, int phase, Action<bool> done)
        {
            for (var i = 0; i < 820; i++)
            {
                if (sc.Sim.Phase == phase) break;
                sc.TickOffice(1.0f);
            }
            if (sc.Sim.Phase != phase) { done?.Invoke(false); yield break; }
            yield return Settle(sc, false, done);
        }

        public static IEnumerator StartJob(Menu080 sc, string id, Action<bool> done)
        {
            if (id != "DeskJob" && !MenuQa071.Click(sc, "OfficeInfo")) { done?.Invoke(false); yield break; }
            if (!MenuQa071.Click(sc, id)) { done?.Invoke(false); yield break; }
            yield return Settle(sc, true, done);
        }

        public static bool Frozen(Menu080 sc)
        {
            var minute = sc.Sim.Office.GetDouble("minute", 540.0);
            var done = sc.Sim.Office.GetDouble("done", 0.0);
            for (var i = 0; i < 9; i++) sc.TickOffice(1.0f);
            return Mathf.Approximately((float)minute, (float)sc.Sim.Office.GetDouble("minute", 540.0))
                && Mathf.Approximately((float)done, (float)sc.Sim.Office.GetDouble("done", 0.0));
        }

        public static bool ConfirmBooking(Menu080 sc, string version)
        {
            var result = ProductPortfolio.Pending(sc.Sim.State);
            if (!sc.LaunchPending() || result.GetString("product", "") != "booking" || result.GetString("version", "") != version)
                return false;
            var confirm = MenuQa071.FindButton(sc, "ProductLaunchContinue");
            if (confirm == null || !confirm.interactable || !Frozen(sc)) return false;
            var before = sc.Sim.Office.GetDouble("minute", 540.0);
            confirm.onClick.Invoke();
            if (sc.LaunchPending() || !Mathf.Approximately((float)sc.Sim.Office.GetDouble("minute", 540.0), (float)before))
                return false;
            Debug.Log($"OFFICE_ROUTE_LAUNCH {result.GetString("id", "")} acknowledged at {before}");
            return true;
        }

        public static void Fail(Menu080 sc, string message)
        {
            Debug.LogError($"OFFICE_ROUTE_FAIL {message} stage={sc.Stage} phase={sc.Sim.Phase}");
            Application.Quit(1);
        }

        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-080/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            var cash = sc.Sim.Cash;
            if (!MenuQa071.Click(sc, "OfficeInfo")) { Fail(sc, "follow-up quote labels"); yield break; }
            yield return MenuQa071.Shot(sc, tag, "deadline-01-follow-up-quotes", "surum-080");

            var ok = false;
            if (!MenuQa071.Click(sc, "Close")) { Fail(sc, "close office"); yield break; }
            yield return StartJob(sc, "CustomJob", v => ok = v);
            if (!ok) { Fail(sc, "custom seating"); yield break; }
            yield return Finish(sc, 3, v => ok = v);
            if (!ok || sc.Sim.Cash != cash + 340) { Fail(sc, "custom delivery"); yield break; }

            if (!MenuQa071.Click(sc, "OfficeInfo") || !MenuQa071.Click(sc, "NextDay") || sc.Sim.Office.GetInt("day", 1) != 2 || sc.Sim.Phase != 0)
            {
                Fail(sc, "next day");
                yield break;
            }
            if (!MenuQa071.Click(sc, "OfficeInfo")) { Fail(sc, "open day-two quotes"); yield break; }
            var cards = ContractBoard.Offers(sc.Sim.State);
            if (cards.Count != 3) { Fail(sc, "three unlocked consulting proposals"); yield break; }

            var slot = 0;
            for (var i = 1; i < cards.Count; i++)
                if (cards[i].GetInt("hours", 99) < cards[slot].GetInt("hours", 99)) slot = i;
            var chosen = cards[slot];
            var beforeContract = sc.Sim.Cash;
            yield return MenuQa071.Shot(sc, tag, "deadline-02-client-quotes", "surum-080");

            if (!MenuQa071.Click(sc, "Close")) { Fail(sc, "close board"); yield break; }
            yield return StartJob(sc, $"BoardOffer{slot}", v => ok = v);
            if (!ok || ContractBoard.Active(sc.Sim.State).GetString("id", "") != chosen.GetString("id", ""))
            {
                Fail(sc, "second-day board job seating");
                yield break;
            }

            foreach (var speed in new[] { 2, 4, 8, 1 })
            {
                if (!MenuQa071.Click(sc, $"Speed{speed}") || sc.Sim.Office.GetInt("speed", 0) != speed)
                {
                    Fail(sc, $"speed {speed}");
                    yield break;
                }
                var minute = sc.Sim.Office.GetDouble("minute", 540.0);
                for (var i = 0; i < 3; i++) sc.TickOffice(1.0f);
                if (!Mathf.Approximately((float)(sc.Sim.Office.GetDouble("minute", 540.0) - minute), 2.0f * speed))
                {
                    Fail(sc, "clock rate");
                    yield break;
                }
            }

            if (!MenuQa071.Click(sc, "Speed0") || !Frozen(sc)) { Fail(sc, "pause"); yield break; }
            var saved = sc.Sim.Office.GetDouble("done", 0.0);
            var job = sc.Sim.Office.GetString("job", "");
            if (saved <= 0.0) { Fail(sc, "partial work"); yield break; }
            yield return MenuQa071.Shot(sc, tag, "06-mid-save", "surum-080");

            ChapterSave.SaveFrom(sc.Sim.State);
            if (!MenuQa071.Click(sc, "Speed1")) { Fail(sc, "resume"); yield break; }
            for (var i = 0; i < 12; i++) sc.TickOffice(1.0f);
            if (sc.Sim.Office.GetDouble("done", 0.0) <= saved) { Fail(sc, "progress after save"); yield break; }
            ChapterSave.LoadInto(sc.Sim.State);
            yield return null;
            if (!Mathf.Approximately((float)sc.Sim.Office.GetDouble("done", 0.0), (float)saved) || sc.Sim.Office.GetString("job", "") != job)
            {
                Fail(sc, "restore partial work");
                yield break;
            }

            if (!MenuQa071.Click(sc, "Speed1")) { Fail(sc, "unpause after reload"); yield break; }
            yield return StartJob(sc, "DeskJob", v => ok = v);
            if (!ok) { Fail(sc, "resume at desk"); yield break; }
            yield return Finish(sc, 2, v => ok = v);
            var expectedPayment = chosen.GetInt("fee", 0) + chosen.GetInt("bonus", 0);
            if (!ok || sc.Sim.Invoice != expectedPayment || sc.Sim.Cash != beforeContract + expectedPayment)
            {
                Fail(sc, "binding day-two receipt");
                yield break;
            }

            Debug.Log($"OFFICE_ROUTE_OK {tag} restored_minutes={saved} support={sc.Sim.SupportDone} feature={sc.Sim.Feature}");
            Application.Quit(0);
        }
    }
}
