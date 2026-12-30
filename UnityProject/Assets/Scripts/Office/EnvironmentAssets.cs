using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using SaaSGame.Adapters;

namespace SaaSGame.Office
{
    /// <summary>
    /// Lightweight cached loader for modular environment PBR textures and GLB meshes.
    /// </summary>
    public class EnvironmentAssets
    {
        public static readonly string EnvDir = "environment";
        public static readonly string TexDir = "environment/textures";

        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

        public static Texture2D LoadTexture(string relativePath)
        {
            if (TexCache.TryGetValue(relativePath, out var cached)) return cached;

            Texture2D tex = null;
            var fullPath = Path.Combine(Application.dataPath, "Art", relativePath);
            if (File.Exists(fullPath))
            {
                var bytes = File.ReadAllBytes(fullPath);
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!tex.LoadImage(bytes, false))
                {
                    Object.Destroy(tex);
                    tex = null;
                }
                else
                {
                    tex.wrapMode = TextureWrapMode.Repeat;
                    tex.filterMode = FilterMode.Trilinear;
                    tex.anisoLevel = 8;
                    tex.Apply(true, false);
                }
            }
            if (tex == null)
            {
                tex = Resources.Load<Texture2D>(Path.ChangeExtension(relativePath, null));
            }
            TexCache[relativePath] = tex;
            return tex;
        }

        public static Material PbrMaterial(
            string texName,
            float tileMeters = 2.4f,
            Color? tint = null,
            bool triplanar = true,
            float roughnessVal = 0.92f,
            float normalStrength = 0.75f)
        {
            var albedoColor = tint ?? Color.white;
            var key = $"{texName}:{tileMeters:F2}:{ColorUtility.ToHtmlStringRGBA(albedoColor)}:{triplanar}:{roughnessVal:F2}:{normalStrength:F2}";
            if (MatCache.TryGetValue(key, out var cached)) return cached;

            var mat = NodeHelpers.CreateStandardMaterial(albedoColor, 0f, Mathf.Clamp01(1f - roughnessVal));
            var alb = LoadTexture($"{TexDir}/{texName}_albedo.png");
            if (alb != null)
            {
                mat.mainTexture = alb;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            }
            var nrm = LoadTexture($"{TexDir}/{texName}_normal.png");
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", nrm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", normalStrength);
            }
            var rgh = LoadTexture($"{TexDir}/{texName}_roughness.png");
            if (rgh != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", rgh);
            }
            var inv = 1f / Mathf.Max(tileMeters, 0.1f);
            mat.mainTextureScale = new Vector2(inv, inv);
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", new Vector2(inv, inv));

            MatCache[key] = mat;
            return mat;
        }

        public static Mesh LoadMesh(string assetName)
        {
            if (MeshCache.TryGetValue(assetName, out var cached)) return cached;

            var res = Resources.Load<GameObject>($"{EnvDir}/{assetName}");
            Mesh extracted = null;
            if (res != null)
            {
                extracted = ExtractFirstMesh(res);
            }
            if (extracted == null)
            {
                var meshRes = Resources.Load<Mesh>($"{EnvDir}/{assetName}");
                if (meshRes != null) extracted = meshRes;
            }
            MeshCache[assetName] = extracted;
            return extracted;
        }

        public static async Task<Mesh> LoadMeshAsync(string assetName)
        {
            if (MeshCache.TryGetValue(assetName, out var cached) && cached != null) return cached;

            var go = await AssetLoader.LoadGlbAsync($"{EnvDir}/{assetName}.glb");
            if (go == null) return null;
            var extracted = ExtractFirstMesh(go);
            PrefabCache[assetName] = go;
            go.SetActive(false);
            Object.DontDestroyOnLoad(go);
            MeshCache[assetName] = extracted;
            return extracted;
        }

        private static Mesh ExtractFirstMesh(GameObject root)
        {
            if (root == null) return null;
            var direct = root.GetComponent<MeshFilter>();
            if (direct != null && direct.sharedMesh != null) return direct.sharedMesh;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf != null && mf.sharedMesh != null) return mf.sharedMesh;
            }
            return null;
        }

        public static void RegisterNightMaterials(
            Renderer renderer,
            List<Material> lampMats,
            List<Material> winWarmA,
            List<Material> winWarmB)
        {
            if (renderer == null) return;
            var mats = renderer.sharedMaterials;
            if (mats == null) return;
            foreach (var mat in mats)
            {
                if (mat == null) continue;
                var mname = mat.name ?? "";
                if (mname.StartsWith("WarmLampGlow") || mname.StartsWith("BollardGlow"))
                {
                    mat.EnableKeyword("_EMISSION");
                    if (lampMats != null && !lampMats.Contains(mat)) lampMats.Add(mat);
                }
                else if (mname.StartsWith("WindowWarmA"))
                {
                    mat.EnableKeyword("_EMISSION");
                    if (winWarmA != null && !winWarmA.Contains(mat)) winWarmA.Add(mat);
                }
                else if (mname.StartsWith("WindowWarmB"))
                {
                    mat.EnableKeyword("_EMISSION");
                    if (winWarmB != null && !winWarmB.Contains(mat)) winWarmB.Add(mat);
                }
            }
        }

        public static GameObject SpawnMesh(
            Transform parent,
            string assetName,
            Vector3 pos,
            float yawRad = 0f,
            Vector3? scaleVec = null,
            bool excludePick = true,
            ShadowCastingMode castShadow = ShadowCastingMode.On)
        {
            GameObject go = null;
            var resPrefab = Resources.Load<GameObject>($"{EnvDir}/{assetName}");
            if (resPrefab != null)
            {
                go = Object.Instantiate(resPrefab);
                go.name = assetName;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    r.shadowCastingMode = castShadow;
            }
            else if (PrefabCache.TryGetValue(assetName, out var template) && template != null)
            {
                go = Object.Instantiate(template);
                go.name = assetName;
                go.SetActive(true);
            }
            else
            {
                var mesh = LoadMesh(assetName);
                if (mesh != null)
                {
                    go = new GameObject(assetName, typeof(MeshFilter), typeof(MeshRenderer));
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = NodeHelpers.CreateStandardMaterial(new Color(0.55f, 0.62f, 0.58f), 0f, 0.15f);
                    mr.shadowCastingMode = castShadow;
                }
            }
            if (go == null) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = castShadow;

            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.AngleAxis(yawRad * Mathf.Rad2Deg, Vector3.up);
            go.transform.localScale = scaleVec ?? Vector3.one;
            if (excludePick) go.tag = "Untagged";
            return go;
        }
    }
}
