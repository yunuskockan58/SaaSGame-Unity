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

        public static async Task<GameObject> LoadGlbAsync(string relativePath, Transform parent = null)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                Debug.LogError("[AssetLoader] Empty GLB path.");
                return null;
            }

            var fromResources = LoadGlb(relativePath, parent);
            if (fromResources != null) return fromResources;

            var normalized = relativePath.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrEmpty(Application.streamingAssetsPath))
            {
                Debug.LogError($"[AssetLoader] GLB not found in Resources: {normalized}");
                return null;
            }

            var streamingPath = Path.Combine(Application.streamingAssetsPath, normalized);
            if (!File.Exists(streamingPath))
            {
                Debug.LogError($"[AssetLoader] GLB not found in Resources or StreamingAssets: {normalized}");
                return null;
            }

            var bytes = await File.ReadAllBytesAsync(streamingPath);
            GltfImport gltf = null;
            GameObject root = null;
            var keepAlive = false;
            try
            {
                gltf = new GltfImport();
                var loaded = await gltf.Load(bytes, new Uri(streamingPath));
                if (!loaded)
                {
                    Debug.LogError($"[AssetLoader] Failed to import GLB: {normalized}");
                    return null;
                }

                root = new GameObject(Path.GetFileNameWithoutExtension(normalized));
                if (parent != null) root.transform.SetParent(parent, false);

                var instantiated = await gltf.InstantiateMainSceneAsync(root.transform);
                if (!instantiated)
                {
                    Debug.LogError($"[AssetLoader] Failed to instantiate GLB scene: {normalized}");
                    NodeHelpers.SafeDestroy(root);
                    return null;
                }

                var lifetime = root.AddComponent<GlbImportLifetime>();
                lifetime.Bind(gltf);
                keepAlive = true;
                return root;
            }
            finally
            {
                if (!keepAlive) gltf?.Dispose();
            }
        }

        private static string NormalizeResourcePath(string relativePath)
        {
            var normalized = relativePath.Replace('\\', '/').TrimStart('/');
            if (normalized.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring("Resources/".Length);
            return Path.ChangeExtension(normalized, null);
        }

        private sealed class GlbImportLifetime : MonoBehaviour
        {
            private GltfImport _gltf;

            internal void Bind(GltfImport gltf) => _gltf = gltf;

            private void OnDestroy()
            {
                _gltf?.Dispose();
                _gltf = null;
            }
        }
    }
}
