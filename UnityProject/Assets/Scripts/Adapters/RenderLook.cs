using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SaaSGame.Adapters
{
    /// <summary>The one place that defines the overall picture: ambient light, reflections and camera grading.</summary>
    public static class RenderLook
    {
        private static VolumeProfile _profile;
        private static Cubemap _studioReflection;

        /// <summary>Soft light from all sides; ceilings brighter than floors so shapes keep their volume.</summary>
        public static void SetAmbient(Color color)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = color * 1.08f;
            RenderSettings.ambientEquatorColor = color * 0.94f;
            RenderSettings.ambientGroundColor = new Color(color.r * 0.80f, color.g * 0.76f, color.b * 0.70f, 1f);
        }

        public static void Setup(Transform parent)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = StudioReflection();
            RenderSettings.reflectionIntensity = 0.55f;

            var go = new GameObject("LookVolume");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();
        }

        public static void Grade(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.dithering = true;
        }

        private static VolumeProfile Profile()
        {
            if (_profile != null) return _profile;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.hideFlags = HideFlags.HideAndDontSave;

            var tone = _profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.Neutral;

            var color = _profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0.18f;
            color.contrast.value = 7f;
            color.saturation.value = 2f;
            color.colorFilter.value = Color.white;
            color.hueShift.value = 0f;

            var bloom = _profile.Add<Bloom>(false);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.18f);
            bloom.scatter.Override(0.6f);
            return _profile;
        }

        private static Cubemap StudioReflection()
        {
            if (_studioReflection != null) return _studioReflection;
            const int size = 16;
            var map = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "StudioReflection", hideFlags = HideFlags.HideAndDontSave };
            for (var f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                var px = new Color[size * size];
                for (var i = 0; i < px.Length; i++)
                {
                    var up = face == CubemapFace.PositiveY ? 1f
                        : face == CubemapFace.NegativeY ? 0f
                        : 1f - (i / size) / (size - 1f);
                    px[i] = Color.Lerp(new Color(0.34f, 0.32f, 0.30f), new Color(0.90f, 0.93f, 0.97f), up);
                }
                map.SetPixels(px, face);
            }
            map.Apply(true, false);
            _studioReflection = map;
            return map;
        }
    }
}
