using System;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace SaaSGame.Adapters
{
    /// <summary>Loads .glb assets directly from Assets/Art or StreamingAssets via glTFast.</summary>
    public static class AssetLoader
    {
        public static async Task<GameObject> LoadGlbAsync(string relativePath, Transform parent = null)
        {
            var fullPath = Path.Combine(Application.dataPath, "Art", relativePath);
            if (!File.Exists(fullPath))
            {
                Debug.LogError($"[AssetLoader] GLB not found: {fullPath}");
                return null;
            }

            var bytes = await File.ReadAllBytesAsync(fullPath);
            var gltf = new GltfImport();
            var loaded = await gltf.LoadGltfBinary(bytes);
            if (!loaded)
            {
                Debug.LogError($"[AssetLoader] Failed to import GLB: {relativePath}");
                return null;
            }

            var root = new GameObject(Path.GetFileNameWithoutExtension(relativePath));
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            var instantiated = await gltf.InstantiateMainSceneAsync(root.transform);
            if (!instantiated)
            {
                Debug.LogError($"[AssetLoader] Failed to instantiate GLB scene: {relativePath}");
                UnityEngine.Object.Destroy(root);
                return null;
            }

            return root;
        }
    }
}
