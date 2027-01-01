using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SaaSGame.Office
{
    public enum CrewHair { Curly, Crop, SidePart, Quiff, Balding, Afro, Bob, Long, Bun, Ponytail }
    public enum CrewBeard { None, Moustache, Full }
    public enum CrewTop { Jacket, Tee, Sweater, Shirt, Vest }
    public enum CrewExtra { None, Glasses, Headset }

    /// <summary>What one employee looks like. Always the same for the same person, so nothing is saved.</summary>
    public sealed class CrewLook
    {
        public CrewHair Hair;
        public CrewBeard Beard;
        public CrewTop Top;
        public CrewExtra Extra;
        public Color HairColor, Skin, TopColor, Inner, Pants, Shoes, ExtraColor;
        /// <summary>Body width and height against the base model.</summary>
        public Vector2 Build;

        private static readonly Dictionary<string, Color> RoleColors = new Dictionary<string, Color>
        {
            ["systems"] = Hex("#ca7238"),
            ["dev"] = Hex("#8655ae"),
            ["sales"] = Hex("#d79852"),
            ["support"] = Hex("#24ae9c"),
            ["network"] = Hex("#437cc9"),
        };

        private static readonly Color[] HairColors = { Hex("#241b17"), Hex("#3b2a22"), Hex("#6a4630"), Hex("#9a5230"), Hex("#c79a5c"), Hex("#1b1d24") };
        private static readonly Color[] Greys = { Hex("#8b8f96"), Hex("#c9ccd1") };
        private static readonly Color[] Skins = { Hex("#f3d0b6"), Hex("#e5b895"), Hex("#d29a74"), Hex("#b67a55"), Hex("#8a5a3e"), Hex("#64402d") };
        private static readonly Color[] PantColors = { Hex("#33435c"), Hex("#2b2e35"), Hex("#a58d68"), Hex("#6d7480"), Hex("#4d5a43"), Hex("#5c4336") };
        private static readonly Color[] ShoeColors = { Hex("#f1f2f4"), Hex("#2a2320"), Hex("#7a4b2c"), Hex("#c4473d"), Hex("#3b5f8f") };
        private static readonly Color[] ExtraColors = { Hex("#20242c"), Hex("#6b4a30"), Hex("#2f5f7c"), Hex("#9c3d3d") };

        private static readonly CrewHair[] ShortHair = { CrewHair.Crop, CrewHair.SidePart, CrewHair.Quiff, CrewHair.Curly, CrewHair.Balding, CrewHair.Afro };
        private static readonly CrewHair[] LongHair = { CrewHair.Long, CrewHair.Bob, CrewHair.Bun, CrewHair.Ponytail, CrewHair.Afro };
        private static readonly CrewHair[] AnyHair = { CrewHair.Bob, CrewHair.Curly, CrewHair.Bun, CrewHair.SidePart, CrewHair.Afro };
        private static readonly HashSet<string> LongHairNames = new HashSet<string> { "Ece", "Duru", "İpek", "Defne", "Selin", "Aylin", "Ela" };
        private static readonly HashSet<string> AnyHairNames = new HashSet<string> { "Deniz", "Ekin" };

        private static Color Hex(string html) => ColorUtility.TryParseHtmlString(html, out var c) ? c : Color.white;

        private static uint Seed(string key)
        {
            var h = 2166136261u;
            foreach (var b in Encoding.UTF8.GetBytes(key)) h = unchecked((h ^ b) * 16777619u);
            return h;
        }

        /// <summary>Independent picks: each feature stirs the seed on its own, so looks do not come in fixed sets.</summary>
        private static int Pick(uint seed, int feature, int count)
        {
            unchecked
            {
                var x = seed + (uint)feature * 0x9E3779B9u;
                x = (x ^ (x >> 16)) * 0x85EBCA6Bu;
                x = (x ^ (x >> 13)) * 0xC2B2AE35u;
                return (int)((x ^ (x >> 16)) % (uint)count);
            }
        }

        public static CrewLook For(string id, string name, string role, int years = 0)
        {
            var seed = Seed($"{id}|{name}|{role}");
            var first = (name ?? "").Split(' ')[0];
            var hairs = LongHairNames.Contains(first) ? LongHair : AnyHairNames.Contains(first) ? AnyHair : ShortHair;
            var look = new CrewLook
            {
                Hair = hairs[Pick(seed, 1, hairs.Length)],
                Top = (CrewTop)Pick(seed, 2, 5),
                HairColor = HairColors[Pick(seed, 3, HairColors.Length)],
                Skin = Skins[Pick(seed, 4, Skins.Length)],
                Pants = PantColors[Pick(seed, 5, PantColors.Length)],
                Shoes = ShoeColors[Pick(seed, 6, ShoeColors.Length)],
                ExtraColor = ExtraColors[Pick(seed, 7, ExtraColors.Length)],
                Build = new Vector2(0.95f + Pick(seed, 8, 5) * 0.03f, 0.955f + Pick(seed, 9, 5) * 0.02f),
            };
            if (hairs == ShortHair)
                look.Beard = Pick(seed, 10, 6) switch { 0 => CrewBeard.Full, 1 => CrewBeard.Full, 2 => CrewBeard.Moustache, _ => CrewBeard.None };
            // Light hair on dark skin and a bald junior both read as mistakes.
            if (Pick(seed, 4, Skins.Length) >= 3 && look.HairColor.grayscale > 0.35f) look.HairColor = HairColors[0];
            if (years >= 7) look.HairColor = Pick(seed, 11, 2) == 0 ? Greys[Pick(seed, 12, 2)] : look.HairColor;
            else if (years < 4 && look.Hair == CrewHair.Balding) look.Hair = CrewHair.Crop;

            look.Extra = role == "support" || role == "sales"
                ? Pick(seed, 13, 3) == 0 ? CrewExtra.Glasses : CrewExtra.Headset
                : Pick(seed, 13, 5) < 2 ? CrewExtra.Glasses : CrewExtra.None;

            // The role stays readable from far away: its colour is always the largest patch of clothing.
            var tint = RoleColors.TryGetValue(role ?? "", out var rc) ? rc : Hex("#5b7290");
            Color.RGBToHSV(tint, out var h, out var s, out var v);
            look.TopColor = Color.HSVToRGB(Mathf.Repeat(h + (Pick(seed, 14, 7) - 3) * 0.006f, 1f), s, Mathf.Clamp(v + (Pick(seed, 15, 7) - 3) * 0.04f, 0.4f, 0.95f));
            look.Inner = Pick(seed, 16, 3) switch { 0 => Hex("#f2ede2"), 1 => Hex("#dfe6ee"), _ => Hex("#3a404b") };
            return look;
        }
    }

    /// <summary>Soft low-poly hair, beards and small face parts, in the space of the head bone.</summary>
    public static class CrewMeshes
    {
        private static readonly Vector3 Head = new Vector3(0f, 0.194f, -0.004f);
        private static readonly Vector3 Skull = new Vector3(0.191f, 0.172f, 0.172f);
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        private static Mesh Cached(string key, Func<Mesh> make)
        {
            if (Cache.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            mesh = make();
            mesh.name = "Crew_" + key;
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return Cache[key] = mesh;
        }

        private static float Along((float deg, float y)[] line, float deg)
        {
            deg = Mathf.Abs(deg);
            for (var i = 1; i < line.Length; i++)
                if (deg <= line[i].deg)
                    return Mathf.Lerp(line[i - 1].y, line[i].y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(line[i - 1].deg, line[i].deg, deg)));
            return line[line.Length - 1].y;
        }

        // Height of the lower hair edge from the middle of the head; 0 degrees is the face, 180 the nape.
        private static readonly (float, float)[] ShortLine = { (0, .085f), (42, .085f), (60, .03f), (72, -.02f), (82, .012f), (102, .012f), (120, -.06f), (180, -.10f) };
        private static readonly (float, float)[] TiedLine = { (0, .095f), (40, .09f), (66, .03f), (105, .012f), (125, -.05f), (180, -.09f) };
        private static readonly (float, float)[] BobLine = { (0, .066f), (34, .066f), (50, -.02f), (62, -.15f), (180, -.165f) };
        private static readonly (float, float)[] LongLine = { (0, .098f), (28, .09f), (50, -.01f), (64, -.19f), (110, -.23f), (180, -.33f) };

        /// <summary>One closed piece of hair on the skull between two heights; its edges sink into the skin.</summary>
        private static Mesh Patch(float from, float to, Func<float, float> top, Func<float, float> bottom, Func<float, float, float> volume, int columns = 44, int rows = 12)
        {
            var whole = to - from >= 359f;
            var at = new List<Vector3>();
            var tri = new List<int>();
            for (var c = 0; c <= columns; c++)
            {
                var deg = Mathf.Lerp(from, to, c / (float)columns);
                var signed = Mathf.DeltaAngle(0f, deg);
                var a0 = Mathf.Acos(Mathf.Clamp(top(signed) / Skull.y, -0.98f, 1f));
                var a1 = Mathf.Acos(Mathf.Clamp(bottom(signed) / Skull.y, -0.98f, 1f));
                for (var r = 0; r <= rows; r++)
                {
                    var t = r / (float)rows;
                    var a = Mathf.Lerp(a0, a1, t);
                    var edge = Mathf.Clamp01((1f - t) * 6f);
                    if (a0 > 0.05f) edge = Mathf.Min(edge, Mathf.Clamp01(t * 6f));
                    if (!whole) edge = Mathf.Min(edge, Mathf.Clamp01(Mathf.Min(c, columns - c) / 3f));
                    var lift = Mathf.Lerp(-0.012f, volume(signed, Mathf.Cos(a)), Mathf.Sqrt(edge));
                    at.Add(On(deg, a, lift));
                }
            }
            Stitch(tri, 0, columns, rows, false);
            return Build(at, tri);
        }

        private static Vector3 On(float deg, float a, float lift)
        {
            var f = deg * Mathf.Deg2Rad;
            return Head + new Vector3((Skull.x + lift) * Mathf.Sin(a) * Mathf.Sin(f), (Skull.y + lift) * Mathf.Cos(a), (Skull.z + lift) * Mathf.Sin(a) * Mathf.Cos(f));
        }

        /// <summary>Hair that leaves the skull at ear height and falls straight down, with an inner side.</summary>
        private static Mesh Hanging((float, float)[] line, float volume, float flare)
        {
            const int columns = 52, rows = 16;
            var at = new List<Vector3>();
            foreach (var inner in new[] { false, true })
            {
                for (var c = 0; c <= columns; c++)
                {
                    var deg = 360f * c / columns;
                    var signed = Mathf.DeltaAngle(0f, deg);
                    var end = Along(line, signed);
                    var turn = Mathf.Acos(Mathf.Clamp(end / Skull.y, 0f, 1f));
                    var arc = turn * 0.18f;
                    var drop = Mathf.Max(0f, -end);
                    var side = Mathf.Abs(Mathf.Sin(signed * Mathf.Deg2Rad));
                    var lift = volume + 0.022f * side * side + 0.003f * Mathf.Sin(signed * 0.21f);
                    for (var r = 0; r <= rows; r++)
                    {
                        var s = r / (float)rows * (arc + drop);
                        var a = arc > 0f ? Mathf.Min(s / 0.18f, turn) : 0f;
                        var fall = Mathf.Max(0f, s - arc);
                        var thin = inner ? lift - 0.022f - (drop > 0f ? 0f : 0.01f) : lift * (r == rows ? 0.75f : 1f);
                        var p = On(deg, a, thin);
                        if (fall > 0f)
                        {
                            var k = 1f + flare * Mathf.Sin(fall / Mathf.Max(0.01f, drop) * Mathf.PI * 0.9f) - 0.08f * fall / Mathf.Max(0.01f, drop);
                            p = new Vector3(p.x * k, p.y - fall, (p.z - Head.z) * k + Head.z);
                        }
                        at.Add(p);
                    }
                }
            }
            var tri = new List<int>();
            var half = (columns + 1) * (rows + 1);
            Stitch(tri, 0, columns, rows, false);
            Stitch(tri, half, columns, rows, true);
            for (var c = 0; c < columns; c++)
            {
                int a = c * (rows + 1) + rows, b = a + rows + 1;
                tri.AddRange(new[] { a, a + half, b, b, a + half, b + half });
            }
            return Build(at, tri);
        }

        private static void Stitch(List<int> tri, int start, int columns, int rows, bool flip)
        {
            for (var c = 0; c < columns; c++)
                for (var r = 0; r < rows; r++)
                {
                    int a = start + c * (rows + 1) + r, b = a + rows + 1;
                    tri.AddRange(flip ? new[] { a, b, a + 1, b, b + 1, a + 1 } : new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
        }

        private static Mesh Build(List<Vector3> at, List<int> tri)
        {
            var mesh = new Mesh();
            mesh.SetVertices(at);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            // Seam columns share positions but not vertices: average them so no line shows.
            var normals = mesh.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 20000f);
            for (var i = 0; i < at.Count; i++) { sum.TryGetValue(Key(at[i]), out var n); sum[Key(at[i])] = n + normals[i]; }
            for (var i = 0; i < at.Count; i++) normals[i] = sum[Key(at[i])].normalized;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A round tube through the points; the radius may change along it.</summary>
        private static Mesh Tube(IReadOnlyList<Vector3> path, Func<float, float> radius, bool closed = false, int sides = 8)
        {
            var at = new List<Vector3>();
            var tri = new List<int>();
            var n = path.Count;
            var rings = closed ? n + 1 : n;
            var up = Vector3.up;
            for (var i = 0; i < rings; i++)
            {
                var here = path[i % n];
                var ahead = closed ? path[(i + 1) % n] - path[(i + n - 1) % n] : path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)];
                ahead.Normalize();
                if (Mathf.Abs(Vector3.Dot(ahead, up)) > 0.95f) up = Vector3.forward;
                var x = Vector3.Cross(up, ahead).normalized;
                var y = Vector3.Cross(ahead, x);
                for (var k = 0; k <= sides; k++)
                {
                    var a = Mathf.PI * 2f * k / sides;
                    at.Add(here + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius(i / (float)(rings - 1)));
                }
            }
            Stitch(tri, 0, rings - 1, sides, false);
            return Build(at, tri);
        }

        private static Mesh Join(params Mesh[] parts)
        {
            var c = new CombineInstance[parts.Length];
            for (var i = 0; i < parts.Length; i++) c[i] = new CombineInstance { mesh = parts[i], transform = Matrix4x4.identity };
            var mesh = new Mesh();
            mesh.CombineMeshes(c, true, true);
            return mesh;
        }

        private static List<Vector3> Ring(Vector3 centre, float rx, float ry, int steps, Func<float, Vector3> plane)
        {
            var list = new List<Vector3>();
            for (var i = 0; i < steps; i++)
            {
                var a = Mathf.PI * 2f * i / steps;
                var p = plane(a);
                list.Add(centre + new Vector3(p.x * rx, p.y * ry, p.z * rx));
            }
            return list;
        }

        private static Mesh Ball(Vector3 centre, Vector3 r)
        {
            var at = new List<Vector3>();
            var tri = new List<int>();
            for (var c = 0; c <= 16; c++)
                for (var k = 0; k <= 10; k++)
                {
                    float f = Mathf.PI * 2f * c / 16f, a = Mathf.PI * k / 10f;
                    at.Add(centre + new Vector3(r.x * Mathf.Sin(a) * Mathf.Sin(f), r.y * Mathf.Cos(a), r.z * Mathf.Sin(a) * Mathf.Cos(f)));
                }
            Stitch(tri, 0, 16, 10, false);
            return Build(at, tri);
        }

        /// <summary>Null for the curls that are part of the base model.</summary>
        public static Mesh Hair(CrewHair style)
        {
            if (style == CrewHair.Curly) return null;
            return Cached("hair_" + style, () =>
            {
                float Strand(float deg) => 0.0025f * Mathf.Sin(deg * 0.35f);
                switch (style)
                {
                    case CrewHair.Crop:
                        return Patch(0, 360, _ => Skull.y, d => Along(ShortLine, d), (d, h) => 0.010f + 0.010f * Mathf.Max(0f, h));
                    case CrewHair.SidePart:
                        return Patch(0, 360, _ => Skull.y, d => Along(ShortLine, d) - 0.030f * Mathf.Max(0f, Mathf.Sin((d + 20f) * Mathf.Deg2Rad)) * Mathf.Max(0f, Mathf.Cos(d * Mathf.Deg2Rad)),
                            (d, h) => 0.020f + Strand(d) + 0.026f * Mathf.Max(0f, h) * (0.6f + 0.4f * Mathf.Sin(d * Mathf.Deg2Rad)));
                    case CrewHair.Quiff:
                        return Patch(0, 360, _ => Skull.y, d => Along(ShortLine, d),
                            (d, h) => 0.010f + Strand(d) + 0.062f * Mathf.Clamp01(h * 1.5f - 0.35f) * (0.45f + 0.55f * Mathf.Max(0f, Mathf.Cos(d * Mathf.Deg2Rad))));
                    case CrewHair.Balding:
                        return Patch(68, 292, _ => 0.072f, d => Along(ShortLine, d), (d, h) => 0.014f);
                    case CrewHair.Afro:
                        return Patch(0, 360, _ => Skull.y, d => Along(ShortLine, d) - 0.012f,
                            (d, h) => 0.060f + 0.010f * Mathf.Sin(d * 0.157f) * Mathf.Sin(h * 9f) + 0.006f * Mathf.Cos(d * 0.262f), 60, 18);
                    case CrewHair.Bob:
                        return Hanging(BobLine, 0.020f, 0.06f);
                    case CrewHair.Long:
                        return Hanging(LongLine, 0.018f, 0.03f);
                    default:
                    {
                        var cap = Patch(0, 360, _ => Skull.y, d => Along(TiedLine, d), (d, h) => 0.014f + 0.006f * Mathf.Max(0f, h) + Strand(d));
                        if (style == CrewHair.Bun)
                            return Join(cap, Ball(new Vector3(0f, 0.405f, -0.075f), new Vector3(0.078f, 0.066f, 0.074f)));
                        var tail = new List<Vector3>();
                        for (var i = 0; i <= 12; i++)
                        {
                            var t = i / 12f;
                            tail.Add(new Vector3(0f, 0.30f + 0.05f * Mathf.Sin(t * Mathf.PI * 0.6f) - 0.33f * t * t, -0.165f - 0.10f * Mathf.Sin(t * Mathf.PI * 0.62f)));
                        }
                        return Join(cap, Tube(tail, t => Mathf.Lerp(0.022f, 0.052f, Mathf.Clamp01(t * 4f)) * Mathf.Sqrt(Mathf.Clamp01((1f - t) * 1.6f)), false, 12));
                    }
                }
            });
        }

        public static Mesh Beard(CrewBeard kind) => kind == CrewBeard.None ? null : Cached("beard_" + kind, () => kind == CrewBeard.Full
            ? Patch(-82, 82, d => Mathf.Lerp(-0.060f, 0.02f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 80f, Mathf.Abs(d)))), _ => -0.158f,
                (d, h) => 0.016f + 0.014f * Mathf.Clamp01(-h - 0.3f) * Mathf.Max(0f, Mathf.Cos(d * Mathf.Deg2Rad)), 32, 10)
            : Join(Ball(new Vector3(0.026f, 0.124f, 0.166f), new Vector3(0.034f, 0.012f, 0.014f)), Ball(new Vector3(-0.026f, 0.124f, 0.166f), new Vector3(0.034f, 0.012f, 0.014f))));

        /// <summary>1 smiles, 0 is calm, -1 is unhappy.</summary>
        public static Mesh Mouth(int mood) => Cached("mouth_" + mood, () =>
        {
            var path = new List<Vector3>();
            for (var i = 0; i <= 10; i++)
            {
                var u = i / 5f - 1f;
                var bend = mood > 0 ? 0.017f * u * u - 0.010f : mood < 0 ? 0.006f - 0.015f * u * u : 0.003f * u * u;
                path.Add(new Vector3(0.040f * u, 0.104f + bend, 0.172f - 0.010f * u * u));
            }
            return Tube(path, t => 0.0055f * Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(t, 1f - t) * 8f + 0.25f)));
        });

        public static Mesh OpenMouth => Cached("mouth_open", () => Ball(new Vector3(0f, 0.102f, 0.168f), new Vector3(0.022f, 0.016f, 0.008f)));

        public static Mesh ClosedEyes => Cached("eyes_closed", () =>
        {
            Mesh Lid(float side)
            {
                var path = new List<Vector3>();
                for (var i = 0; i <= 8; i++)
                {
                    var u = i / 4f - 1f;
                    path.Add(new Vector3(side * 0.070f + 0.032f * u, 0.190f + 0.010f * u * u, 0.168f - 0.008f * Mathf.Abs(u) - 0.010f * u * side));
                }
                return Tube(path, _ => 0.0055f);
            }
            return Join(Lid(-1f), Lid(1f));
        });

        public static Mesh Glasses => Cached("glasses", () =>
        {
            Mesh Lens(float side) => Tube(Ring(new Vector3(side * 0.071f, 0.193f, 0.190f), 0.050f, 0.050f, 20, a => new Vector3(Mathf.Cos(a), Mathf.Sin(a), -0.16f * side * Mathf.Cos(a))), _ => 0.0052f, true, 6);
            Mesh Arm(float side) => Tube(new[] { new Vector3(side * 0.120f, 0.200f, 0.182f), new Vector3(side * 0.172f, 0.200f, 0.110f), new Vector3(side * 0.198f, 0.196f, 0.010f) }, _ => 0.0048f, false, 6);
            return Join(Lens(-1f), Lens(1f), Arm(-1f), Arm(1f), Tube(new[] { new Vector3(-0.022f, 0.198f, 0.197f), new Vector3(0f, 0.204f, 0.199f), new Vector3(0.022f, 0.198f, 0.197f) }, _ => 0.0048f, false, 6));
        });

        public static Mesh Headset(float room) => Cached("headset_" + room, () =>
        {
            var band = new List<Vector3>();
            for (var i = 0; i <= 18; i++)
            {
                var a = Mathf.PI * i / 18f;
                band.Add(new Vector3(Mathf.Cos(a) * (0.214f + room * 0.6f), 0.160f + Mathf.Sin(a) * (0.216f + room), -0.005f));
            }
            var x = 0.212f + room * 0.6f;
            return Join(Tube(band, _ => 0.010f, false, 8),
                Ball(new Vector3(x, 0.150f, -0.002f), new Vector3(0.024f, 0.046f, 0.042f)),
                Ball(new Vector3(-x, 0.150f, -0.002f), new Vector3(0.024f, 0.046f, 0.042f)),
                Tube(new[] { new Vector3(x, 0.125f, 0.02f), new Vector3(x - 0.02f, 0.080f, 0.11f), new Vector3(0.115f, 0.078f, 0.175f), new Vector3(0.075f, 0.086f, 0.192f) }, t => t > 0.9f ? 0.011f : 0.005f, false, 6));
        });

        /// <summary>Round neckline, in the space of the body bone.</summary>
        public static Mesh Collar => Cached("collar", () => Tube(Ring(new Vector3(0f, 0.362f, 0.004f), 0.078f, 0.014f, 20, a => new Vector3(Mathf.Cos(a), -Mathf.Sin(a), Mathf.Sin(a))), _ => 0.015f, true));

        public static Mesh Tie => Cached("tie", () => Join(
            Ball(new Vector3(0f, 0.345f, 0.098f), new Vector3(0.020f, 0.016f, 0.012f)),
            Tube(new[] { new Vector3(0f, 0.340f, 0.098f), new Vector3(0f, 0.270f, 0.114f), new Vector3(0f, 0.170f, 0.114f), new Vector3(0f, 0.140f, 0.108f) }, t => t < 0.1f ? 0.011f : t > 0.9f ? 0.004f : 0.013f + 0.008f * t, false, 6)));

        public static Mesh Phone => Cached("phone", () =>
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var source = cube.GetComponent<MeshFilter>().sharedMesh;
            var mesh = new Mesh();
            mesh.CombineMeshes(new[] { new CombineInstance { mesh = source, transform = Matrix4x4.Scale(new Vector3(0.046f, 0.086f, 0.010f)) } }, true, true);
            Adapters.NodeHelpers.SafeDestroy(cube);
            return mesh;
        });
    }
}
