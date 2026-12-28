using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace SaaSGame.Core
{
    /// <summary>Godot Vector2i replacement (UnityEngine-free).</summary>
    public readonly struct Int2 : IEquatable<Int2>
    {
        public readonly int X;
        public readonly int Y;

        public Int2(int x, int y)
        {
            X = x;
            Y = y;
        }

        public static Int2 Zero => new Int2(0, 0);
        public static Int2 One => new Int2(1, 1);

        public bool Equals(Int2 other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Int2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X}, {Y})";

        public static Int2 operator +(Int2 a, Int2 b) => new Int2(a.X + b.X, a.Y + b.Y);
        public static Int2 operator -(Int2 a, Int2 b) => new Int2(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(Int2 a, Int2 b) => a.Equals(b);
        public static bool operator !=(Int2 a, Int2 b) => !a.Equals(b);
    }

    /// <summary>Godot Vector3i replacement (UnityEngine-free).</summary>
    public readonly struct Int3 : IEquatable<Int3>
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Z;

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

    /// <summary>Godot Color replacement (UnityEngine-free).</summary>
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

    /// <summary>Godot print / push_warning / push_error adapter for Core.</summary>
    public static class LogAdapter
    {
        public static Action<string> InfoSink = Console.WriteLine;
        public static Action<string> WarnSink = msg => Console.Error.WriteLine($"[WARN] {msg}");
        public static Action<string> ErrorSink = msg => Console.Error.WriteLine($"[ERROR] {msg}");

        public static void Info(string message) => InfoSink?.Invoke(message);
        public static void Warn(string message) => WarnSink?.Invoke(message);
        public static void Error(string message) => ErrorSink?.Invoke(message);
    }

    /// <summary>Seedable RNG matching Godot randf / randi_range semantics.</summary>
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

    /// <summary>JSON utility replacing Godot JSON.parse_string / JSON.stringify.</summary>
    public static class JsonHelper
    {
        public static T LoadFromFile<T>(string path)
        {
            var json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<T>(json);
        }

        public static Dictionary<string, object> ParseDict(string json)
        {
            return JsonConvert.DeserializeObject<Dictionary<string, object>>(json)
                   ?? new Dictionary<string, object>();
        }

        public static string Stringify(object value, bool indented = false)
        {
            return JsonConvert.SerializeObject(value, indented ? Formatting.Indented : Formatting.None);
        }
    }

    /// <summary>Numeric helpers replacing Godot global math functions.</summary>
    public static class MathHelpers
    {
        public static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);
        public static int Clampi(int value, int min, int max) => Math.Clamp(value, min, max);
        public static double Lerp(double from, double to, double weight) => from + (to - from) * weight;
        public static double InverseLerp(double from, double to, double value)
            => Math.Abs(to - from) < 1e-12 ? 0.0 : (value - from) / (to - from);
        public static double Snapped(double value, double step)
            => step == 0.0 ? value : Math.Round(value / step) * step;
    }

    /// <summary>GDScript Dictionary.get(key, default) and safe typed accessors.</summary>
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

        public static Dictionary<string, object> GetDict(this Dictionary<string, object> dict, string key)
            => dict != null && dict.TryGetValue(key, out var val) && val is Dictionary<string, object> d ? d : new Dictionary<string, object>();

        public static List<object> GetList(this Dictionary<string, object> dict, string key)
            => dict != null && dict.TryGetValue(key, out var val) && val is List<object> l ? l : new List<object>();
    }
}
