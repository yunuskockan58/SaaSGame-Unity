using System.Collections.Generic;
using UnityEngine;

namespace SaaSGame.Office
{
    /// <summary>
    /// Original, tabletop-scale keepsakes. Only geometry: no commands, stock or cost.
    /// </summary>
    public class DeskPersonals
    {
        public static readonly Dictionary<string, Vector3> Anchors = new Dictionary<string, Vector3>
        {
            ["mug"] = new Vector3(0.49f, 0f, 0.215f),
            ["photo"] = new Vector3(-0.459f, 0f, -0.005f),
            ["notepad"] = new Vector3(0.321f, 0.014f, 0.186f),
        };

        public static readonly Color Paper = Hex("#fff0cf");
        public static readonly Color Edge = Hex("#343443");

        private static Color Hex(string html)
        {
            ColorUtility.TryParseHtmlString(html, out var c);
            return c;
        }

        private static int PosMod(int value, int modulus)
        {
            var r = value % modulus;
            return r < 0 ? r + modulus : r;
        }

        private static int StableHash(string value)
        {
            if (string.IsNullOrEmpty(value)) return 0;
            unchecked
            {
                int h = 5381;
                foreach (var c in value)
                    h = ((h << 5) + h) + c;
                return h;
            }
        }

        private static Color Darken(Color c, float amount)
        {
            var f = 1f - amount;
            return new Color(c.r * f, c.g * f, c.b * f, c.a);
        }

        private static Color Lighten(Color c, float amount)
        {
            return new Color(
                c.r + (1f - c.r) * amount,
                c.g + (1f - c.g) * amount,
                c.b + (1f - c.b) * amount,
                c.a);
        }

        public static void Paint(StudioHardware h, string worker)
        {
            var seedNo = StableHash(worker);
            var accent = Color.HSVToRGB(PosMod(seedNo * 137, 360) / 360f, 0.70f, 0.91f);
            if (worker == "systems") accent = Hex("#e8903f");
            else if (worker == "dev") accent = Hex("#ac77d5");

            var role = string.IsNullOrEmpty(worker) ? "" : worker.Split('_')[0];
            if (role == "support") accent = Hex("#24ae9c");
            else if (role == "network") accent = Hex("#437cc9");

            var dark = Darken(accent, 0.38f);

            // A glazed two-tone mug, open dark surface, light lip, hollow ear.
            h.Frame = Matrix4x4.TRS(Anchors["mug"], Quaternion.AngleAxis(0.30f * Mathf.Rad2Deg, Vector3.up), Vector3.one);
            h.Disc(0f, 0.006f, 0f, 0.083f, 0.012f, dark);
            h.Disc(0f, 0.061f, 0f, 0.095f, 0.106f, accent);
            h.Disc(0f, 0.087f, 0f, 0.097f, 0.012f, Paper);
            h.Disc(0f, 0.116f, 0f, 0.099f, 0.011f, Paper);
            h.Disc(0f, 0.122f, 0f, 0.083f, 0.002f, Hex("#593b2f"));
            for (var k = 0; k < 10; k++)
            {
                var a0 = Mathf.PI * 2f * k / 10f;
                var a1 = Mathf.PI * 2f * (k + 1) / 10f;
                var p = new Vector3(0.047f + 0.022f * Mathf.Cos(a0), 0.064f + 0.031f * Mathf.Sin(a0), 0f);
                var q = new Vector3(0.047f + 0.022f * Mathf.Cos(a1), 0.064f + 0.031f * Mathf.Sin(a1), 0f);
                h.Part((p + q) * 0.5f, new Vector3(Vector3.Distance(p, q) + 0.006f, 0.011f, 0.016f), accent,
                    new Vector3(0f, 0f, Mathf.Atan2(q.y - p.y, q.x - p.x)));
            }

            // A freestanding, two-legged frame; original postcard art, not a text label.
            h.Frame = Matrix4x4.TRS(Anchors["photo"], Quaternion.AngleAxis(-0.23f * Mathf.Rad2Deg, Vector3.up), Vector3.one);
            h.Part(new Vector3(0f, 0.008f, -0.001f), new Vector3(0.164f, 0.016f, 0.071f), dark);
            h.Part(new Vector3(0f, 0.073f, -0.026f), new Vector3(0.022f, 0.146f, 0.014f), Edge, new Vector3(0.32f, 0f, 0f));
            h.Part(new Vector3(0f, 0.096f, 0.003f), new Vector3(0.166f, 0.159f, 0.017f), Edge);
            h.Part(new Vector3(0f, 0.096f, 0.014f), new Vector3(0.156f, 0.148f, 0.006f), Paper);
            h.Part(new Vector3(0f, 0.099f, 0.019f), new Vector3(0.134f, 0.117f, 0.004f), Hex("#8acbdc"));
            h.Disc(0.038f, 0.133f, 0.023f, 0.029f, 0.003f, Hex("#fff2af"), true);
            var variant = PosMod(seedNo, 3);
            var coasts = new[] { Hex("#467d75"), Hex("#526b9b"), Hex("#ae805b") };
            var coast = coasts[variant];
            Triangle(h, new Vector3(-0.067f, 0.051f, 0.025f), new Vector3(-0.034f, 0.120f, 0.025f), new Vector3(0.025f, 0.051f, 0.025f), coast);
            Triangle(h, new Vector3(-0.024f, 0.051f, 0.027f), new Vector3(0.014f, 0.104f, 0.027f), new Vector3(0.064f, 0.051f, 0.027f), Lighten(coast, 0.23f));
            h.Part(new Vector3(0f, 0.053f, 0.03f), new Vector3(0.134f, 0.021f, 0.004f), dark);
            h.Part(new Vector3(0.023f, 0.033f, 0.02f), new Vector3(0.048f, 0.004f, 0.003f), accent);

            // A cloth-bound field notebook on the free edge of the mouse pad.
            h.Frame = Matrix4x4.TRS(Anchors["notepad"], Quaternion.AngleAxis(-0.13f * Mathf.Rad2Deg, Vector3.up), Vector3.one);
            h.Part(new Vector3(0f, 0.003f, 0f), new Vector3(0.128f, 0.006f, 0.153f), dark);
            h.Part(new Vector3(0f, 0.010f, 0f), new Vector3(0.124f, 0.010f, 0.147f), Paper);
            h.Part(new Vector3(0f, 0.018f, 0f), new Vector3(0.129f, 0.006f, 0.154f), accent);
            h.Part(new Vector3(-0.047f, 0.023f, 0f), new Vector3(0.013f, 0.004f, 0.154f), dark);
            h.Part(new Vector3(0.012f, 0.024f, -0.021f), new Vector3(0.065f, 0.005f, 0.041f), Paper);
            for (var i = 0; i < 2; i++)
                h.Part(new Vector3(0.009f, 0.028f, -0.028f + i * 0.012f), new Vector3(0.034f - i * 0.009f, 0.003f, 0.003f), Edge);
            for (var i = 0; i < 4; i++)
                h.Part(new Vector3(-0.062f, 0.024f, -0.049f + i * 0.034f), new Vector3(0.022f, 0.008f, 0.009f), Paper);

            // Role-specific keepsakes (geometry only, not sellable equipment).
            if (role == "support")
            {
                h.Part(new Vector3(0.138f, 0.012f, -0.024f), new Vector3(0.105f, 0.022f, 0.084f), dark);
                h.Part(new Vector3(0.138f, 0.050f, -0.025f), new Vector3(0.025f, 0.070f, 0.025f), Paper, new Vector3(0.16f, 0f, 0f));
                for (var k = 0; k < 8; k++)
                {
                    var a = Mathf.PI * k / 8f;
                    var b = Mathf.PI * (k + 1) / 8f;
                    var p = new Vector3(0.138f + 0.050f * Mathf.Cos(a), 0.065f + 0.053f * Mathf.Sin(a), -0.025f);
                    var q = new Vector3(0.138f + 0.050f * Mathf.Cos(b), 0.065f + 0.053f * Mathf.Sin(b), -0.025f);
                    h.Part((p + q) * 0.5f, new Vector3(Vector3.Distance(p, q) + 0.003f, 0.012f, 0.017f), Edge,
                        new Vector3(0f, 0f, Mathf.Atan2(q.y - p.y, q.x - p.x)));
                }
                foreach (var signX in new[] { -1f, 1f })
                    h.Part(new Vector3(0.138f + 0.05f * signX, 0.064f, -0.025f), new Vector3(0.025f, 0.039f, 0.034f), accent);
            }
            else if (role == "network")
            {
                h.Part(new Vector3(0.134f, 0.021f, -0.018f), new Vector3(0.066f, 0.036f, 0.112f), dark);
                h.Part(new Vector3(0.134f, 0.040f, -0.041f), new Vector3(0.048f, 0.005f, 0.032f), Paper);
                for (var i = 0; i < 3; i++)
                    h.Part(new Vector3(0.12f + 0.013f * i, 0.042f, 0.002f), new Vector3(0.008f, 0.006f, 0.012f),
                        i < 2 ? Hex("#87dc91") : Hex("#ffbf60"));
                h.Part(new Vector3(0.133f, 0.017f, 0.056f), new Vector3(0.021f, 0.014f, 0.047f), Edge);
                h.Part(new Vector3(0.150f, 0.017f, 0.078f), new Vector3(0.047f, 0.014f, 0.017f), accent);
            }
            h.Frame = Matrix4x4.identity;
        }

        public static void Triangle(StudioHardware h, Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            var normal = h.Frame.MultiplyVector(Vector3.forward).normalized;
            h.AddTriangle(h.Frame.MultiplyPoint3x4(a), h.Frame.MultiplyPoint3x4(b), h.Frame.MultiplyPoint3x4(c), normal, color);
        }
    }
}
