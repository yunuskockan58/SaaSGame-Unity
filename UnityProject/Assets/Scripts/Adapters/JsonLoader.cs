using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace SaaSGame.Adapters
{
    /// <summary>Unity adapter for loading data/*.json files from Assets/Data.</summary>
    public static class JsonLoader
    {
        public static string DataRoot => Path.Combine(Application.dataPath, "Data");

        public static string ReadText(string relativePath)
        {
            var path = Path.Combine(DataRoot, relativePath);
            if (!File.Exists(path))
            {
                Debug.LogError($"[JsonLoader] File not found: {path}");
                return string.Empty;
            }
            return File.ReadAllText(path);
        }

        public static T Load<T>(string relativePath)
        {
            var text = ReadText(relativePath);
            return string.IsNullOrEmpty(text) ? default : JsonConvert.DeserializeObject<T>(text);
        }

        public static Dictionary<string, object> LoadDict(string relativePath)
        {
            return Load<Dictionary<string, object>>(relativePath) ?? new Dictionary<string, object>();
        }
    }
}
