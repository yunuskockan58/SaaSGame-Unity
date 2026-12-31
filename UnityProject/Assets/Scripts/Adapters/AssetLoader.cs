using System;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace SaaSGame.Adapters
{
    /// <summary>
    /// Loads .glb assets cleanly from Resources (primary) with an optional StreamingAssets glTFast fallback.
    /// </summary>
    public static class AssetLoader
    {
        public static GameObject LoadGlb(string relativePath, Transform parent = null)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return null;
            var resourcePath = NormalizeResourcePath(relativePath);
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;

            var instance = UnityEngine.Object.Instantiate(prefab, parent, false);
            instance.name = Path.GetFileNameWithoutExtension(resourcePath);
            return instance;
        }

        private static string NormalizeResourcePath(string relativePath)
        {
            var normalized = relativePath.Replace('\\', '/').TrimStart('/');
            if (normalized.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring("Resources/".Length);
            return Path.ChangeExtension(normalized, null);
        }
    }
}
