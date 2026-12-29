using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace SaaSGame.UI
{
    /// <summary>
    /// Localization resolver and headline formatter backed by DisplayPrefs and LocaleEn.
    /// </summary>
    public static class DisplayText
    {
        public static string Pref => DisplayPrefs.DefaultPath;
        public static string Locale = "tr";

        private static readonly HashSet<string> SupportedPacks = new HashSet<string>(StringComparer.Ordinal) { "en" };
        private static readonly Regex DollarRegex = new Regex(@"([+−-]?)([0-9]+) USD", RegexOptions.Compiled);
        private static readonly Regex MarkerRegex = new Regex(@"%[+]?d|%s", RegexOptions.Compiled);

        public static void ReadLanguage()
        {
            DisplayPrefs.Read();
            Locale = DisplayPrefs.Language;
        }

        public static bool Change(string code)
        {
            if (code != "tr" && !SupportedPacks.Contains(code)) return false;
            Locale = code;
            DisplayPrefs.Language = code;
            return DisplayPrefs.Store();
        }

        public static string L(string key)
        {
            if (key == null) return "";
            if (!SupportedPacks.Contains(Locale)) return key;
            return LocaleEn.UI.TryGetValue(key, out var val) ? val : key;
        }

        public static string Dollars(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return DollarRegex.Replace(value, m => m.Groups[1].Value + "$" + m.Groups[2].Value);
        }

        public static string Literal(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var sb = new StringBuilder(value.Length + 8);
            foreach (char c in value)
            {
                if (@"\.^$|?*+()[]{}".IndexOf(c) >= 0) sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static string StateLine(string template, string value, string translated)
        {
            var marks = MarkerRegex.Matches(template);
            var expr = new StringBuilder("^");
            int pos = 0;
            foreach (Match m in marks)
            {
                expr.Append(Literal(template.Substring(pos, m.Index - pos)));
                expr.Append(m.Value == "%s" ? "(.*?)" : @"([+−-]?[0-9]+)");
                pos = m.Index + m.Length;
            }
            expr.Append(Literal(template.Substring(pos))).Append('$');

            Regex regex;
            try
            {
                regex = new Regex(expr.ToString());
            }
            catch
            {
                return "";
            }

            var hit = regex.Match(value);
            if (!hit.Success) return "";

            var args = new object[marks.Count];
            for (int i = 0; i < marks.Count; i++)
            {
                string raw = hit.Groups[i + 1].Value;
                if (marks[i].Value == "%s")
                {
                    args[i] = L(raw);
                }
                else
                {
                    int.TryParse(raw.Replace("−", "-"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int num);
                    args[i] = num;
                }
            }
            return args.Length == 0 ? translated : FormatPrintf(translated, args);
        }

        private static string FormatPrintf(string fmt, object[] args)
        {
            int idx = 0;
            return MarkerRegex.Replace(fmt, m =>
            {
                if (idx >= args.Length) return m.Value;
                object a = args[idx++];
                if (m.Value == "%+d" && a is int iv) return iv.ToString("+#;-#;0", CultureInfo.InvariantCulture);
                if (m.Value == "%d" && a is int iv2) return iv2.ToString(CultureInfo.InvariantCulture);
                return a?.ToString() ?? "";
            });
        }

        public static string Saved(string message)
        {
            string v = (message ?? "").Replace(((char)8378).ToString(), "USD");
            if (!SupportedPacks.Contains(Locale)) return Dollars(v);
            if (LocaleEn.HEAD.TryGetValue(v, out var exact)) return Dollars(exact);

            int at = v.IndexOf(" Nedeni:", StringComparison.Ordinal);
            if (at > 0)
                return Saved(v.Substring(0, at)) + Saved(v.Substring(at));

            foreach (var kv in LocaleEn.HEAD)
            {
                if (kv.Key.IndexOf('%') < 0) continue;
                string matchLine = StateLine(kv.Key, v, kv.Value);
                if (!string.IsNullOrEmpty(matchLine)) return Dollars(matchLine);
            }
            return L("Kaydedilmiş vardiya açık. Bir sonraki adım aşağıda.");
        }

        public static string VersionLabel() => string.IsNullOrEmpty(Application.version) ? "?" : Application.version;
    }
}
