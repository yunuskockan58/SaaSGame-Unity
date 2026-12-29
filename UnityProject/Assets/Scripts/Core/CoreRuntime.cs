using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SaaSGame.Core
{
    /// <summary>Engine-agnostic 2D integer vector.</summary>
    public struct Int2 : IEquatable<Int2>
    {
        public int X;
        public int Y;

        public Int2(int x, int y)
        {
            X = x;
            Y = y;
        }

        public static Int2 Zero => new Int2(0, 0);
        public static Int2 One => new Int2(1, 1);
        public static Int2 Left => new Int2(-1, 0);
        public static Int2 Right => new Int2(1, 0);
        public static Int2 Up => new Int2(0, -1);
        public static Int2 Down => new Int2(0, 1);

        public bool Equals(Int2 other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Int2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X}, {Y})";

        public static Int2 operator +(Int2 a, Int2 b) => new Int2(a.X + b.X, a.Y + b.Y);
        public static Int2 operator -(Int2 a, Int2 b) => new Int2(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(Int2 a, Int2 b) => a.Equals(b);
        public static bool operator !=(Int2 a, Int2 b) => !a.Equals(b);
    }

    /// <summary>Engine-agnostic 3D integer vector.</summary>
    public struct Int3 : IEquatable<Int3>
    {
        public int X;
        public int Y;
        public int Z;

        public Int3(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Int3 Zero => new Int3(0, 0, 0);
        public static Int3 One => new Int3(1, 1, 1);

        public bool Equals(Int3 other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object obj) => obj is Int3 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public override string ToString() => $"({X}, {Y}, {Z})";

        public static Int3 operator +(Int3 a, Int3 b) => new Int3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Int3 operator -(Int3 a, Int3 b) => new Int3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static bool operator ==(Int3 a, Int3 b) => a.Equals(b);
        public static bool operator !=(Int3 a, Int3 b) => !a.Equals(b);
    }

    /// <summary>Engine-agnostic RGBA color.</summary>
    public readonly struct ColorRgba : IEquatable<ColorRgba>
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;

        public ColorRgba(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public bool Equals(ColorRgba other) => R == other.R && G == other.G && B == other.B && A == other.A;
        public override bool Equals(object obj) => obj is ColorRgba other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(R, G, B, A);
        public override string ToString() => $"({R}, {G}, {B}, {A})";
    }

    /// <summary>Logging adapter for Core.</summary>
    public static class LogAdapter
    {
        public static Action<string> InfoSink = Console.WriteLine;
        public static Action<string> WarnSink = msg => Console.Error.WriteLine($"[WARN] {msg}");
        public static Action<string> ErrorSink = msg => Console.Error.WriteLine($"[ERROR] {msg}");

        public static void Info(string message) => InfoSink?.Invoke(message);
        public static void Warn(string message) => WarnSink?.Invoke(message);
        public static void Error(string message) => ErrorSink?.Invoke(message);
    }

    /// <summary>Seedable RNG with deterministic float/int range helpers.</summary>
    public class SeededRandom
    {
        private Random _rng;

        public SeededRandom(int seed = 0)
        {
            _rng = seed == 0 ? new Random() : new Random(seed);
        }

        public void SetSeed(int seed) => _rng = new Random(seed);
        public double Randf() => _rng.NextDouble();
        public double RandfRange(double min, double max) => min + (_rng.NextDouble() * (max - min));
        public int Randi() => _rng.Next();
        public int RandiRange(int minInclusive, int maxInclusive) => _rng.Next(minInclusive, maxInclusive + 1);
    }

    /// <summary>JSON utility for parsing and serializing dictionaries/lists.</summary>
    public static class JsonHelper
    {
        public static string ResolveDataPath(string relativePath)
        {
            if (File.Exists(relativePath)) return relativePath;
            var unityAssets = Path.Combine("Assets", relativePath);
            if (File.Exists(unityAssets)) return unityAssets;
            var baseDir = Path.Combine(AppContext.BaseDirectory, relativePath);
            if (File.Exists(baseDir)) return baseDir;
            return relativePath;
        }

        public static bool DataFileExists(string relativePath)
            => File.Exists(ResolveDataPath(relativePath));

        public static string ReadDataFile(string relativePath)
            => File.ReadAllText(ResolveDataPath(relativePath));
        public static T LoadFromFile<T>(string path)
        {
            var json = ReadDataFile(path);
            return JsonConvert.DeserializeObject<T>(json);
        }

        public static Dictionary<string, object> ParseDict(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new Dictionary<string, object>();
            var token = JToken.Parse(json);
            return NormalizeJsonToken(token) as Dictionary<string, object>
                   ?? new Dictionary<string, object>();
        }

        private static object NormalizeJsonToken(JToken token)
        {
            if (token == null) return null;
            switch (token.Type)
            {
                case JTokenType.Object:
                    var dict = new Dictionary<string, object>();
                    foreach (var prop in ((JObject)token).Properties())
                        dict[prop.Name] = NormalizeJsonToken(prop.Value);
                    return dict;
                case JTokenType.Array:
                    var list = new List<object>();
                    foreach (var item in (JArray)token)
                        list.Add(NormalizeJsonToken(item));
                    return list;
                case JTokenType.Integer:
                    var l = token.Value<long>();
                    return l >= int.MinValue && l <= int.MaxValue ? (int)l : l;
                case JTokenType.Float:
                    return token.Value<double>();
                case JTokenType.Boolean:
                    return token.Value<bool>();
                case JTokenType.String:
                    return token.Value<string>();
                case JTokenType.Null:
                case JTokenType.Undefined:
                    return null;
                default:
                    return (token as JValue)?.Value;
            }
        }

        public static string Stringify(object value, bool indented = false)
        {
            return JsonConvert.SerializeObject(value, indented ? Formatting.Indented : Formatting.None);
        }
    }

    /// <summary>Numeric math helper functions for Core.</summary>
    public static class MathHelpers
    {
        public static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);
        public static float Clampf(double value, double min, double max) => (float)Math.Clamp(value, min, max);
        public static int Clampi(int value, int min, int max) => Math.Clamp(value, min, max);
        public static double Lerp(double from, double to, double weight) => from + (to - from) * weight;
        public static double InverseLerp(double from, double to, double value)
            => Math.Abs(to - from) < 1e-12 ? 0.0 : (value - from) / (to - from);
        public static double Snapped(double value, double step)
            => step == 0.0 ? value : Math.Round(value / step) * step;
        public static int PosMod(int a, int b) => b == 0 ? 0 : ((a % b) + b) % b;
        public static double PosMod(double a, double b) => b == 0 ? 0 : ((a % b) + b) % b;
        public static int Mini(int a, int b) => Math.Min(a, b);
        public static int Maxi(int a, int b) => Math.Max(a, b);
        public static float Minf(float a, float b) => Math.Min(a, b);
        public static float Maxf(float a, float b) => Math.Max(a, b);
        public static bool IsEqualApprox(double a, double b, double eps = 1e-5) => Math.Abs(a - b) <= eps;
    }

    /// <summary>Unity-style alias/wrapper for Int2 (UnityEngine-free).</summary>
    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int X;
        public int Y;

        public Vector2Int(int x, int y) { X = x; Y = y; }
        public static Vector2Int Zero => new Vector2Int(0, 0);
        public static Vector2Int One => new Vector2Int(1, 1);
        public static Vector2Int Left => new Vector2Int(-1, 0);
        public static Vector2Int Right => new Vector2Int(1, 0);
        public static Vector2Int Up => new Vector2Int(0, -1);
        public static Vector2Int Down => new Vector2Int(0, 1);

        public static implicit operator Int2(Vector2Int v) => new Int2(v.X, v.Y);
        public static implicit operator Vector2Int(Int2 v) => new Vector2Int(v.X, v.Y);

        public bool Equals(Vector2Int other) => X == other.X && Y == other.Y;
        public int DistanceSquaredTo(Vector2Int other) => (X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y);
        public override bool Equals(object obj) => obj is Vector2Int other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X}, {Y})";

        public static Vector2Int operator +(Vector2Int a, Vector2Int b) => new Vector2Int(a.X + b.X, a.Y + b.Y);
        public static Vector2Int operator -(Vector2Int a, Vector2Int b) => new Vector2Int(a.X - b.X, a.Y - b.Y);
        public static Vector2Int operator *(Vector2Int a, int s) => new Vector2Int(a.X * s, a.Y * s);
        public static Vector2Int operator /(Vector2Int a, int s) => new Vector2Int(a.X / s, a.Y / s);
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.Equals(b);
        public static bool operator !=(Vector2Int a, Vector2Int b) => !a.Equals(b);
    }

    /// <summary>Engine-agnostic 2D integer rectangle.</summary>
    public struct Rect2i : IEquatable<Rect2i>
    {
        public Int2 Position;
        public Int2 Size;

        public Rect2i(Int2 position, Int2 size) { Position = position; Size = size; }
        public Rect2i(int x, int y, int w, int h) { Position = new Int2(x, y); Size = new Int2(w, h); }

        public Int2 End => new Int2(Position.X + Size.X, Position.Y + Size.Y);
        public int Area => Size.X > 0 && Size.Y > 0 ? Size.X * Size.Y : 0;
        public bool HasArea() => Size.X > 0 && Size.Y > 0;
        public bool HasPoint(Int2 p) => p.X >= Position.X && p.Y >= Position.Y && p.X < End.X && p.Y < End.Y;
        public bool Contains(Int2 p) => HasPoint(p);
        public bool Intersects(Rect2i other)
            => HasArea() && other.HasArea() && Position.X < other.End.X && End.X > other.Position.X && Position.Y < other.End.Y && End.Y > other.Position.Y;
        public bool Encloses(Rect2i other)
            => other.Position.X >= Position.X && other.Position.Y >= Position.Y && other.End.X <= End.X && other.End.Y <= End.Y;
        public Rect2i Expand(Int2 point)
        {
            var x0 = Math.Min(Position.X, point.X);
            var y0 = Math.Min(Position.Y, point.Y);
            var x1 = Math.Max(End.X, point.X + 1);
            var y1 = Math.Max(End.Y, point.Y + 1);
            return new Rect2i(x0, y0, x1 - x0, y1 - y0);
        }

        public bool Equals(Rect2i other) => Position == other.Position && Size == other.Size;
        public override bool Equals(object obj) => obj is Rect2i other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Position, Size);
        public override string ToString() => $"[{Position}, {Size}]";
        public static bool operator ==(Rect2i a, Rect2i b) => a.Equals(b);
        public static bool operator !=(Rect2i a, Rect2i b) => !a.Equals(b);
    }

    /// <summary>Unity-style alias/wrapper for Rect2i (UnityEngine-free).</summary>
    public struct RectInt : IEquatable<RectInt>
    {
        public Vector2Int Position;
        public Vector2Int Size;
        public int X => Position.X;
        public int Y => Position.Y;

        public RectInt(Vector2Int position, Vector2Int size) { Position = position; Size = size; }
        public RectInt(int x, int y, int w, int h) { Position = new Vector2Int(x, y); Size = new Vector2Int(w, h); }

        public Vector2Int End => new Vector2Int(Position.X + Size.X, Position.Y + Size.Y);
        public int Area => Size.X > 0 && Size.Y > 0 ? Size.X * Size.Y : 0;
        public int area => Area;
        public bool HasArea() => Size.X > 0 && Size.Y > 0;
        public bool HasPoint(Vector2Int p) => p.X >= Position.X && p.Y >= Position.Y && p.X < End.X && p.Y < End.Y;
        public bool Contains(Vector2Int p) => HasPoint(p);
        public bool Intersects(RectInt other)
            => HasArea() && other.HasArea() && Position.X < other.End.X && End.X > other.Position.X && Position.Y < other.End.Y && End.Y > other.Position.Y;
        public bool Encloses(RectInt other)
            => other.Position.X >= Position.X && other.Position.Y >= Position.Y && other.End.X <= End.X && other.End.Y <= End.Y;

        public static implicit operator Rect2i(RectInt r) => new Rect2i(r.Position, r.Size);
        public static implicit operator RectInt(Rect2i r) => new RectInt(r.Position, r.Size);

        public bool Equals(RectInt other) => Position == other.Position && Size == other.Size;
        public override bool Equals(object obj) => obj is RectInt other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Position, Size);
        public override string ToString() => $"[{Position}, {Size}]";
        public static bool operator ==(RectInt a, RectInt b) => a.Equals(b);
        public static bool operator !=(RectInt a, RectInt b) => !a.Equals(b);
    }

    public enum AStarDiagonalMode
    {
        Always = 0,
        Never = 1,
        AtLeastOneWalkable = 2,
        OnlyIfNoObstacles = 3,
    }

    /// <summary>Engine-agnostic 4-way/8-way grid A* pathfinder.</summary>
    public class AStarGrid2D
    {
        public Rect2i Region { get; set; }
        public AStarDiagonalMode DiagonalMode { get; set; } = AStarDiagonalMode.Never;
        private bool[] _solid = Array.Empty<bool>();
        private int _w;
        private int _h;
        private int _ox;
        private int _oy;

        public void Update()
        {
            _ox = Region.Position.X;
            _oy = Region.Position.Y;
            _w = Math.Max(0, Region.Size.X);
            _h = Math.Max(0, Region.Size.Y);
            _solid = new bool[_w * _h];
        }

        public bool IsInBoundsV(Int2 id)
            => id.X >= _ox && id.Y >= _oy && id.X < _ox + _w && id.Y < _oy + _h;

        private int Idx(Int2 id) => (id.Y - _oy) * _w + (id.X - _ox);

        public bool IsPointSolid(Int2 id)
            => !IsInBoundsV(id) || _solid[Idx(id)];

        public void SetPointSolid(Int2 id, bool solid = true)
        {
            if (IsInBoundsV(id)) _solid[Idx(id)] = solid;
        }

        public void FillSolidRegion(Rect2i region, bool solid = true)
        {
            var x0 = Math.Max(_ox, region.Position.X);
            var y0 = Math.Max(_oy, region.Position.Y);
            var x1 = Math.Min(_ox + _w, region.End.X);
            var y1 = Math.Min(_oy + _h, region.End.Y);
            for (int y = y0; y < y1; y++)
            {
                var row = (y - _oy) * _w;
                for (int x = x0; x < x1; x++)
                    _solid[row + (x - _ox)] = solid;
            }
        }

        public List<Int2> GetIdPath(Int2 from, Int2 to)
        {
            var result = new List<Int2>();
            if (!IsInBoundsV(from) || !IsInBoundsV(to)) return result;
            if (IsPointSolid(from) || IsPointSolid(to)) return result;
            if (from == to) { result.Add(from); return result; }

            var n = _w * _h;
            var startIdx = Idx(from);
            var goalIdx = Idx(to);
            var cameFrom = new int[n];
            Array.Fill(cameFrom, -1);
            var gScore = new int[n];
            Array.Fill(gScore, int.MaxValue);
            var open = new List<(int idx, int f)>();

            gScore[startIdx] = 0;
            open.Add((startIdx, Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y)));

            ReadOnlySpan<int> dx = stackalloc int[4] { 1, -1, 0, 0 };
            ReadOnlySpan<int> dy = stackalloc int[4] { 0, 0, 1, -1 };

            while (open.Count > 0)
            {
                int bestI = 0;
                int bestF = open[0].f;
                for (int i = 1; i < open.Count; i++)
                {
                    if (open[i].f < bestF) { bestF = open[i].f; bestI = i; }
                }
                var cur = open[bestI].idx;
                open[bestI] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                if (cur == goalIdx)
                {
                    var node = goalIdx;
                    while (node != -1)
                    {
                        var nx = _ox + (node % _w);
                        var ny = _oy + (node / _w);
                        result.Add(new Int2(nx, ny));
                        node = cameFrom[node];
                    }
                    result.Reverse();
                    return result;
                }

                var cx = _ox + (cur % _w);
                var cy = _oy + (cur / _w);
                var curG = gScore[cur];

                for (int d = 0; d < 4; d++)
                {
                    var nx = cx + dx[d];
                    var ny = cy + dy[d];
                    var nid = new Int2(nx, ny);
                    if (!IsInBoundsV(nid)) continue;
                    var ni = Idx(nid);
                    if (_solid[ni]) continue;
                    var tentative = curG + 1;
                    if (tentative < gScore[ni])
                    {
                        cameFrom[ni] = cur;
                        gScore[ni] = tentative;
                        var h = Math.Abs(to.X - nx) + Math.Abs(to.Y - ny);
                        open.Add((ni, tentative + h));
                    }
                }
            }

            return result;
        }
    }

    /// <summary>Vector helper extensions on System.Numerics vectors.</summary>
    public static class VectorExtensions
    {
        public static bool IsFinite(this System.Numerics.Vector3 v)
            => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        public static bool IsFinite(this System.Numerics.Vector2 v)
            => float.IsFinite(v.X) && float.IsFinite(v.Y);
        public static float DistanceTo(this System.Numerics.Vector3 a, System.Numerics.Vector3 b)
            => System.Numerics.Vector3.Distance(a, b);
        public static float DistanceTo(this System.Numerics.Vector2 a, System.Numerics.Vector2 b)
            => System.Numerics.Vector2.Distance(a, b);
        public static bool EqualsApprox(this System.Numerics.Vector3 a, System.Numerics.Vector3 b, float eps = 1e-4f)
            => Math.Abs(a.X - b.X) <= eps && Math.Abs(a.Y - b.Y) <= eps && Math.Abs(a.Z - b.Z) <= eps;
        public static bool EqualsApprox(this System.Numerics.Vector2 a, System.Numerics.Vector2 b, float eps = 1e-4f)
            => Math.Abs(a.X - b.X) <= eps && Math.Abs(a.Y - b.Y) <= eps;
    }

    /// <summary>Host interface for game state actions called from Core/Office.</summary>
    public interface ISimStudioHost
    {
        string StudioReason(Dictionary<string, object> action);
        bool StudioAction(Dictionary<string, object> action);
        void RecordCash(string category, double amount);
    }

    /// <summary>Dictionary safe typed accessor extensions.</summary>
    public static class DictExtensions
    {
        public static object GetOrDefault(this Dictionary<string, object> dict, string key, object defaultValue = null)
            => dict != null && dict.TryGetValue(key, out var val) && val != null ? val : defaultValue;

        public static T GetOrDefault<T>(this Dictionary<string, object> dict, string key, T defaultValue = default)
        {
            if (dict == null || !dict.TryGetValue(key, out var val) || val == null)
                return defaultValue;
            if (val is T typed)
                return typed;
            try
            {
                return (T)Convert.ChangeType(val, typeof(T));
            }
            catch
            {
                return defaultValue;
            }
        }

        public static int GetInt(this Dictionary<string, object> dict, string key, int defaultValue = 0)
            => dict.GetOrDefault(key, defaultValue);

        public static long GetLong(this Dictionary<string, object> dict, string key, long defaultValue = 0)
            => dict.GetOrDefault(key, defaultValue);

        public static double GetDouble(this Dictionary<string, object> dict, string key, double defaultValue = 0.0)
            => dict.GetOrDefault(key, defaultValue);

        public static bool GetBool(this Dictionary<string, object> dict, string key, bool defaultValue = false)
            => dict.GetOrDefault(key, defaultValue);

        public static string GetString(this Dictionary<string, object> dict, string key, string defaultValue = "")
            => dict != null && dict.TryGetValue(key, out var val) && val != null ? val.ToString() : defaultValue;

        public static Dictionary<string, object> GetDict(this Dictionary<string, object> dict, string key, Dictionary<string, object> defaultValue = null)
            => dict != null && dict.TryGetValue(key, out var val) && val is Dictionary<string, object> d ? d : (defaultValue ?? new Dictionary<string, object>());

        public static List<object> GetList(this Dictionary<string, object> dict, string key, List<object> defaultValue = null)
            => dict != null && dict.TryGetValue(key, out var val) && val is List<object> l ? l : (defaultValue ?? new List<object>());

        public static object Get(this Dictionary<string, object> dict, string key, object defaultValue = null)
            => dict.GetOrDefault(key, defaultValue);

        public static Dictionary<string, object> Duplicate(this Dictionary<string, object> dict, bool deep = false)
        {
            if (dict == null) return new Dictionary<string, object>();
            if (!deep) return new Dictionary<string, object>(dict);
            return JsonHelper.ParseDict(JsonHelper.Stringify(dict));
        }

        public static List<object> Duplicate(this List<object> list, bool deep = false)
        {
            if (list == null) return new List<object>();
            if (!deep) return new List<object>(list);
            return Newtonsoft.Json.JsonConvert.DeserializeObject<List<object>>(JsonHelper.Stringify(list)) ?? new List<object>();
        }

        public static bool IsEmpty(this Dictionary<string, object> dict) => dict == null || dict.Count == 0;
        public static bool IsEmpty(this List<object> list) => list == null || list.Count == 0;

        public static object GetOrDefault(this object obj, string key, object defaultValue = null)
            => (obj as Dictionary<string, object>).GetOrDefault(key, defaultValue);
        public static T GetOrDefault<T>(this object obj, string key, T defaultValue = default)
            => (obj as Dictionary<string, object>).GetOrDefault(key, defaultValue);
        public static int GetInt(this object obj, string key, int defaultValue = 0)
            => (obj as Dictionary<string, object>).GetInt(key, defaultValue);
        public static long GetLong(this object obj, string key, long defaultValue = 0)
            => (obj as Dictionary<string, object>).GetLong(key, defaultValue);
        public static double GetDouble(this object obj, string key, double defaultValue = 0.0)
            => (obj as Dictionary<string, object>).GetDouble(key, defaultValue);
        public static bool GetBool(this object obj, string key, bool defaultValue = false)
            => (obj as Dictionary<string, object>).GetBool(key, defaultValue);
        public static string GetString(this object obj, string key, string defaultValue = "")
            => (obj as Dictionary<string, object>).GetString(key, defaultValue);
        public static Dictionary<string, object> GetDict(this object obj, string key, Dictionary<string, object> defaultValue = null)
            => (obj as Dictionary<string, object>).GetDict(key, defaultValue);
        public static List<object> GetList(this object obj, string key, List<object> defaultValue = null)
            => (obj as Dictionary<string, object>).GetList(key, defaultValue);
        public static object Get(this object obj, string key, object defaultValue = null)
            => (obj as Dictionary<string, object>).Get(key, defaultValue);
        public static Dictionary<string, object> Duplicate(this object obj, bool deep = false)
            => (obj as Dictionary<string, object>).Duplicate(deep);
        public static bool ContainsKey(this object obj, string key)
            => obj is Dictionary<string, object> d && d.ContainsKey(key);
        public static bool IsEmpty(this object obj)
            => obj switch
            {
                null => true,
                Dictionary<string, object> d => d.Count == 0,
                List<object> l => l.Count == 0,
                string s => s.Length == 0,
                _ => false
            };
    }
}
