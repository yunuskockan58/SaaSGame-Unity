using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SaaSGame.Adapters
{
    /// <summary>Helper wrappers for creating Unity GameObjects, URP materials, primitives, and safe cleanup.</summary>
    public static class NodeHelpers
    {
        private static readonly int BaseColorFactorId = Shader.PropertyToID("baseColorFactor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock _sharedMpb;

        public static GameObject CreateNode3D(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            return go;
        }

        public static Material CreateStandardMaterial(Color albedo, float metallic = 0f, float smoothness = 0.5f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader) { color = albedo };
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        public static GameObject CreateBox(string name, Vector3 size, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.localScale = size;
            if (parent != null) go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = CreateStandardMaterial(color);
            return go;
        }

        public static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(obj);
            else
                UnityEngine.Object.DestroyImmediate(obj);
        }

        public static void SetStandardTransparency(Material mat, Color color)
        {
            if (mat == null) return;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        }

        public static bool IsTransparent(Material mat)
        {
            return mat != null && mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f && mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT");
        }

        public static void SetGltfTint(Renderer renderer, Color color, string materialNamePrefix = null)
        {
            if (renderer == null) return;
            var mats = renderer.sharedMaterials;
            if (mats == null || mats.Length == 0) return;

            var mpb = _sharedMpb ??= new MaterialPropertyBlock();
            bool hasFilter = !string.IsNullOrEmpty(materialNamePrefix);

            for (int i = 0; i < mats.Length; i++)
            {
                var mat = mats[i];
                if (mat == null) continue;
                if (hasFilter && mat.name.IndexOf(materialNamePrefix, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                mpb.Clear();
                if (mats.Length == 1)
                    renderer.GetPropertyBlock(mpb);
                else
                    renderer.GetPropertyBlock(mpb, i);

                mpb.SetColor(BaseColorFactorId, color);
                mpb.SetColor(BaseColorId, color);
                mpb.SetColor(ColorId, color);

                if (mats.Length == 1)
                    renderer.SetPropertyBlock(mpb);
                else
                    renderer.SetPropertyBlock(mpb, i);
            }
        }

        public static void ClearChildren(Transform root)
        {
            if (root == null) return;
            for (var i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                SafeDestroy(child);
            }
        }
    }
}
