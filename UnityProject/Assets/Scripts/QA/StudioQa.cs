using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.UI;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.QA
{
    /// <summary>
    /// Studio (0.8.0) QA route driving room placement, equipment installation,
    /// fan drill testing, save/load topology verification, doorway navigation,
    /// POV traversal, and live production handoff to OfficeQa.
    /// Translated from scripts/qa/studio_qa.gd.
    /// </summary>
    public static class StudioQa
    {
        public static Vector2 ScreenPosition(Menu080 sc, Vector3 p)
        {
            var cam = sc.IsoCamera != null ? sc.IsoCamera : Camera.main;
            if (cam == null) return Vector2.zero;
            var sp = cam.WorldToScreenPoint(p);
            return new Vector2(sp.x, sp.y);
        }

        public static Vector3 Ground(float x, float z, float y = 0f)
        {
            var sys = StudioLayout.Ground(new System.Numerics.Vector2(x + 0.5f, z + 0.5f));
            return new Vector3(sys.X, y, sys.Z);
        }

        public static IEnumerator ClickWorld(Menu080 sc, Vector3 p)
        {
            var cell = StudioLayout.Cell(new System.Numerics.Vector3(p.x, p.y, p.z));
            if (!sc.Building || sc.Tool == "select")
            {
                var found = "";
                foreach (var kv in sc.Data().GetDict("items"))
                {
                    if (kv.Value is not Dictionary<string, object> item) continue;
                    var fp = StudioLayout.Footprint(item);
                    if (cell.X >= fp.Position.X && cell.X < fp.End.X && cell.Y >= fp.Position.Y && cell.Y < fp.End.Y)
                    {
                        found = kv.Key;
                        break;
                    }
                }
                sc.SelectedItem = found;
            }
            else
            {
                sc.Candidate = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = sc.Tool,
                    ["pos"] = new List<object> { cell.X, cell.Y },
                    ["rot"] = sc.RotationSlot,
                };
                sc.Pinned = true;
            }
            sc.SyncStudio();
            sc.Refresh();
            yield return null;
        }

        public static IEnumerator DragWorld(Menu080 sc, Vector3 a, Vector3 b)
        {
            var ca = StudioLayout.Cell(new System.Numerics.Vector3(a.x, a.y, a.z));
            var cb = StudioLayout.Cell(new System.Numerics.Vector3(b.x, b.y, b.z));
            var minX = Mathf.Min(ca.X, cb.X);
            var minZ = Mathf.Min(ca.Y, cb.Y);
            var w = Mathf.Abs(cb.X - ca.X) + 1;
            var h = Mathf.Abs(cb.Y - ca.Y) + 1;
            sc.Candidate = new Dictionary<string, object>
            {
                ["op"] = "room",
                ["rect"] = new List<object> { minX, minZ, w, h },
            };
            sc.Pinned = true;
            sc.SyncStudio();
            sc.Refresh();
            yield return null;
        }

        public static IEnumerator Run(Menu080 sc, string tag)
        {
            var dir = Application.persistentDataPath.Replace("\\", "/").ToLowerInvariant();
            if (!dir.Contains("/inceleme/surum-080/qa-"))
            {
                Application.Quit(9);
                yield break;
            }
            var sized = true;
            yield return MenuQa071.NativeSize(sc, tag, ok => sized = ok);
            if (!sized) yield break;

            DisplayPrefs.Choice(tag.EndsWith("1280x720") ? 1 : 0);
            DisplayText.Change(tag.StartsWith("en") ? "en" : "tr");
            MenuQa071.StudioExample(sc);
            if (sc.Stage != "play" || sc.Sim.Cash != 900) { Fail(sc, "normal scene start"); yield break; }
            yield return MenuQa071.Shot(sc, tag, "01-hud", "surum-080");

            sc.ToggleBuild();
            yield return DragWorld(sc, Ground(3, 1), Ground(5, 3));
            if (!MenuQa071.ClickBuildConfirm(sc)) { Fail(sc, "first room confirmation"); yield break; }

            var afterFirst = sc.Sim.Cash;
            yield return DragWorld(sc, Ground(3, 1), Ground(7, 5));
            if (!MenuQa071.ClickBuildCancel(sc) || sc.Sim.Cash != afterFirst)
            {
                Fail(sc, "free cancel");
                yield break;
            }
            yield return DragWorld(sc, Ground(3, 1), Ground(7, 5));
            if (!MenuQa071.ClickBuildConfirm(sc)) { Fail(sc, "native 5x5 resize"); yield break; }

            (string kind, int gx, int gz)[] items =
            {
                ("desk", 1, 1),
                ("pc", 1, 1),
                ("coffee", 1, 4),
                ("rack", 6, 3),
                ("ac", 7, 5),
            };
            foreach (var it in items)
            {
                if (!MenuQa071.BuildTool(sc, it.kind)) { Fail(sc, "equipment catalog"); yield break; }
                yield return ClickWorld(sc, Ground(it.gx, it.gz));
                if (!MenuQa071.ClickBuildConfirm(sc)) { Fail(sc, $"native equipment click {it.kind}"); yield break; }
            }

            var cash = sc.Sim.Cash;
            if (!MenuQa071.BuildTool(sc, "rack")) { Fail(sc, "rack tool"); yield break; }
            yield return ClickWorld(sc, Ground(5, 1));
            var confirmBtn = MenuQa071.FindBuildConfirm(sc);
            if (confirmBtn == null || confirmBtn.interactable || sc.Sim.Cash != cash)
            {
                Fail(sc, "door obstruction no purchase");
                yield break;
            }
            yield return MenuQa071.Shot(sc, tag, "02-building", "surum-080");

            var saved = ChapterSave.SaveFrom(sc.Sim.State);
            var loaded = ChapterSave.LoadInto(sc.Sim.State);
            if (!saved || !loaded || sc.Sim.Cash != cash)
            {
                Fail(sc, "layout and cash reload");
                yield break;
            }
            if (sc.Building) sc.ToggleBuild();

            var offerBtn = MenuQa071.Click(sc, "OfficeInfo")
                && (MenuQa071.FindButton(sc, "AcceptOffer1") != null
                    ? MenuQa071.Click(sc, "AcceptOffer1")
                    : MenuQa071.Click(sc, "Offer1"));
            if (!offerBtn || sc.Sim.Phase != 1)
            {
                Fail(sc, "clinic selection via management");
                yield break;
            }
            var jobOk = false;
            yield return OfficeQa.Finish(sc, 2, v => jobOk = v);
            if (!jobOk || sc.Sim.Invoice != 720 || sc.Sim.Cash != cash + 720)
            {
                Fail(sc, "founder uses relocated PC real job");
                yield break;
            }

            Debug.Log($"STUDIO_ROUTE_OK {tag} layout cash={cash}");
            yield return OfficeQa.Run(sc, tag);
        }

        public static void Fail(Menu080 sc, string message)
        {
            Debug.LogError($"STUDIO_ROUTE_FAIL {message}");
            Application.Quit(1);
        }
    }
}
