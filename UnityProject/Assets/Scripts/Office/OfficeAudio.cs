using System;
using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Core;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.Office
{
    /// <summary>
    /// Presentation-only procedural PCM synthesizer. No game RNG, save fields,
    /// master-volume changes, or imported media.
    /// </summary>
    public class OfficeAudio : MonoBehaviour
    {
        // Hooks for unmigrated Faz 6A scripts/ui/display_prefs.gd
        public static Func<int> GetVolumePercent = () => 80;
        public static Func<bool> GetSoundEnabled = () => true;
        public static Func<bool> GetOfficeAmbience = () => true;

        public const int Rate = 16000;
        public static readonly string[] FloorIds = { "wood", "concrete", "carpet", "stone" };
        public const float StepCooldown = 0.28f;

        public static readonly Dictionary<string, float> Gains = new Dictionary<string, float>
        {
            ["key"] = -23.0f, ["coffee"] = -17.0f, ["payment"] = -15.0f,
            ["place"] = -19.0f, ["rotate"] = -22.0f, ["fault"] = -18.0f,
            ["fan"] = -24.0f, ["sofa"] = -23.0f, ["snack"] = -21.0f,
            ["ambience"] = -30.0f,
            ["step_wood"] = -24.0f, ["step_concrete"] = -23.0f,
            ["step_carpet"] = -27.0f, ["step_stone"] = -22.5f,
        };

        public static readonly Dictionary<string, float> Lengths = new Dictionary<string, float>
        {
            ["key"] = 0.053f, ["coffee"] = 0.58f, ["payment"] = 0.34f,
            ["place"] = 0.095f, ["rotate"] = 0.055f, ["fault"] = 0.52f,
            ["fan"] = 0.80f, ["sofa"] = 0.19f, ["snack"] = 0.36f,
            ["ambience"] = 1.60f,
            ["step_wood"] = 0.072f, ["step_concrete"] = 0.068f,
            ["step_carpet"] = 0.088f, ["step_stone"] = 0.075f,
        };

        private static readonly float[] KeyGaps = { 0.13f, 0.21f, 0.11f, 0.67f, 0.15f, 0.34f, 0.94f };
        private static readonly float[] KeyPitch = { 0.91f, 1.05f, 0.98f, 1.13f, 0.94f, 1.02f, 1.08f };

        private readonly Dictionary<string, AudioClip> _streams = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, AudioSource> _voices = new Dictionary<string, AudioSource>();
        private bool _active;
        private bool _primed;
        private bool _coffee;
        private Dictionary<string, object> _social = new Dictionary<string, object>();
        private float _typingIn = 0.25f;
        private int _keyStep;
        private int _lastLevel = -1;
        private bool _enabled;
        private bool _ambience;
        private string _floorId = "wood";
        private float _stepCooldown;
        private int _stepToggle;
        private int _stepCount;
        private float _coffeeAtt = 1.0f;
        private float _ambienceAtt = 1.0f;
        private float _fanAtt = 1.0f;
        public bool Available;

        private void Awake()
        {
            Available = !Application.isBatchMode && (int)AudioSettings.speakerMode != 0;
            if (!Available) return;
            foreach (var kind in Lengths.Keys)
            {
                var child = new GameObject("Office_" + kind);
                child.transform.SetParent(transform, false);
                var voice = child.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.loop = kind == "fan" || kind == "ambience";
                _voices[kind] = voice;
            }
            SyncPreferencesInternal();
        }

        public void ResetScene()
        {
            _primed = false;
            _active = false;
            _coffee = false;
            _social.Clear();
            _typingIn = 0.25f;
            _keyStep = 0;
            _stepCooldown = 0f;
            _stepToggle = 0;
            _stepCount = 0;
            _coffeeAtt = 1f;
            _ambienceAtt = 1f;
            _fanAtt = 1f;
            StopAll();
        }

        private void OnDestroy()
        {
            StopAll();
            foreach (var clip in _streams.Values)
            {
                NodeHelpers.SafeDestroy(clip);
            }
            _streams.Clear();
            _voices.Clear();
        }

        private void StopAll()
        {
            foreach (var voice in _voices.Values)
            {
                if (voice != null && voice.isPlaying) voice.Stop();
            }
        }

        public static string NormalizeFloorId(string floorId)
        {
            return Array.IndexOf(FloorIds, floorId) >= 0 ? floorId : "wood";
        }

        private static float DbToLinear(float db) => Mathf.Pow(10f, db / 20f);

        public static float StepGainLinear(bool soundOn, int volumePct, string floorId = "wood")
        {
            if (!soundOn || volumePct <= 0) return 0f;
            var key = "step_" + NormalizeFloorId(floorId);
            return Mathf.Clamp01(volumePct / 100f) * DbToLinear(Gains[key]);
        }

        public static float AmbienceGainLinear(bool soundOn, int volumePct, bool ambienceOn)
        {
            if (!soundOn || volumePct <= 0 || !ambienceOn) return 0f;
            return Mathf.Clamp01(volumePct / 100f) * DbToLinear(Gains["ambience"]);
        }

        public static float SpatialAttenuation(float camDist, bool enclosedOutside = false)
        {
            var d = float.IsFinite(camDist) ? Mathf.Clamp(camDist, 1f, 40f) : 13.5f;
            var distAtt = 1f - 0.72f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 26f, d));
            if (enclosedOutside) distAtt *= 0.28f;
            return Mathf.Clamp(distAtt, 0.06f, 1f);
        }

        public void SetFloorId(string floorId) => _floorId = NormalizeFloorId(floorId);
        public string GetFloorId() => _floorId;
        public int GetStepCount() => _stepCount;

        public void TickCooldown(float delta)
        {
            if (delta > 0f && float.IsFinite(delta))
                _stepCooldown = Mathf.Max(0f, _stepCooldown - Mathf.Min(delta, 0.25f));
        }

        public bool CanPlayStep() => _stepCooldown <= 0f;

        public bool RegisterStep(float cadence = 1f, string floorId = "")
        {
            if (!string.IsNullOrEmpty(floorId)) SetFloorId(floorId);
            if (_stepCooldown > 0f) return false;
            var c = float.IsFinite(cadence) ? Mathf.Clamp(cadence, 0.75f, 1.45f) : 1f;
            _stepCooldown = Mathf.Max(StepCooldown, 0.42f / c);
            _stepToggle = 1 - _stepToggle;
            _stepCount += 1;
            var key = "step_" + _floorId;
            if (Available && _voices.TryGetValue(key, out var voice))
            {
                SyncPreferencesInternal();
                if (_enabled && _lastLevel > 0)
                {
                    voice.pitch = _stepToggle == 0 ? 0.96f : 1.04f;
                    Play(key);
                }
            }
            return true;
        }

        public bool AmbienceActive()
        {
            return Available && _voices.TryGetValue("ambience", out var v) && v != null && v.isPlaying;
        }

        public void SyncPreferences() => SyncPreferencesInternal();

        private void SyncPreferencesInternal()
        {
            var vol = GetVolumePercent();
            var en = GetSoundEnabled();
            var ambOn = GetOfficeAmbience();
            if (_lastLevel == vol && _enabled == en && _ambience == ambOn) return;
            _lastLevel = vol;
            _enabled = en;
            _ambience = ambOn;
            if (!_enabled || _lastLevel <= 0)
            {
                StopAll();
                return;
            }
            if (!_ambience && _voices.TryGetValue("ambience", out var amb) && amb.isPlaying)
            {
                amb.Stop();
            }
            var master = _lastLevel / 100f;
            foreach (var kv in _voices)
            {
                if (kv.Value != null)
                    kv.Value.volume = Mathf.Clamp01(DbToLinear(Gains[kv.Key]) * master);
            }
        }

        public void UpdateScene(float delta, bool active, int workingCount, bool coffee, float fanLoad, bool fault,
            Dictionary<string, object> social = null, string floorId = "", Dictionary<string, object> spatial = null)
        {
            social ??= new Dictionary<string, object>();
            spatial ??= new Dictionary<string, object>();

            if (!string.IsNullOrEmpty(floorId)) SetFloorId(floorId);
            TickCooldown(delta);

            var camDist = (float)spatial.GetDouble("cam_dist", 13.5);
            var targetAmbAtt = (float)spatial.GetDouble("ambience_att", SpatialAttenuation(camDist, false));
            var targetCoffeeAtt = (float)spatial.GetDouble("coffee_att", SpatialAttenuation(camDist, false));
            var targetFanAtt = (float)spatial.GetDouble("fan_att", 1.0);
            var smooth = (delta > 0f && float.IsFinite(delta)) ? Mathf.Clamp01(delta * 6f) : 1f;
            _ambienceAtt = Mathf.Lerp(_ambienceAtt, Mathf.Clamp(targetAmbAtt, 0.05f, 1f), smooth);
            _coffeeAtt = Mathf.Lerp(_coffeeAtt, Mathf.Clamp(targetCoffeeAtt, 0.05f, 1f), smooth);
            _fanAtt = Mathf.Lerp(_fanAtt, Mathf.Clamp(targetFanAtt, 0.05f, 1f), smooth);

            if (!Available) return;
            SyncPreferencesInternal();
            if (!active)
            {
                if (_active) StopAll();
                _active = false;
                return;
            }
            var fresh = !_primed || !_active;
            _active = true;
            _primed = true;
            var master = _lastLevel / 100f;

            if (!fresh)
            {
                if (coffee && !_coffee)
                {
                    if (_voices.TryGetValue("coffee", out var cv))
                        cv.volume = Mathf.Clamp01(DbToLinear(Gains["coffee"]) * master * _coffeeAtt);
                    Cue("coffee");
                }
                foreach (var kv in social)
                {
                    if (!_social.ContainsKey(kv.Key)) Cue(kv.Value?.ToString() ?? "");
                }
            }
            _social = new Dictionary<string, object>(social);
            _coffee = coffee;
            if (!_enabled || _lastLevel <= 0) return;

            if (_voices.TryGetValue("ambience", out var ambVoice))
            {
                if (_ambience)
                {
                    ambVoice.volume = Mathf.Clamp01(DbToLinear(Gains["ambience"]) * master * _ambienceAtt);
                    if (!ambVoice.isPlaying) Play("ambience");
                }
                else if (ambVoice.isPlaying)
                {
                    ambVoice.Stop();
                }
            }
            if (_voices.TryGetValue("coffee", out var coffeeVoice) && coffeeVoice.isPlaying)
            {
                coffeeVoice.volume = Mathf.Clamp01(DbToLinear(Gains["coffee"]) * master * _coffeeAtt);
            }
            if (workingCount > 0)
            {
                _typingIn -= Mathf.Min(delta, 0.3f);
                if (_typingIn <= 0f)
                {
                    _voices["key"].pitch = KeyPitch[_keyStep];
                    Play("key");
                    _typingIn = KeyGaps[_keyStep] / Mathf.Min(1.4f, 1f + 0.15f * (workingCount - 1));
                    _keyStep = (_keyStep + 1) % KeyGaps.Length;
                }
            }
            else
            {
                _typingIn = 0.25f;
                if (_voices["key"].isPlaying) _voices["key"].Stop();
            }

            var fan = _voices["fan"];
            if (fanLoad < 0f)
            {
                if (fan.isPlaying) fan.Stop();
            }
            else
            {
                var loadRatio = Mathf.Clamp01(fanLoad);
                fan.pitch = 0.78f + 0.36f * loadRatio + (fault ? 0.045f : 0f);
                var db = Gains["fan"] - (1f - loadRatio) * 9f;
                fan.volume = Mathf.Clamp01(DbToLinear(db) * master * _fanAtt);
                if (!fan.isPlaying) Play("fan");
            }
        }

        public void Cue(string kind)
        {
            if (!Available || !_voices.ContainsKey(kind)) return;
            SyncPreferencesInternal();
            if (_enabled && _lastLevel > 0) Play(kind);
        }

        private void Play(string kind)
        {
            if (!_voices.TryGetValue(kind, out var voice) || voice == null) return;
            if (!_streams.TryGetValue(kind, out var clip) || clip == null)
            {
                clip = Synthesize(kind);
                _streams[kind] = clip;
                voice.clip = clip;
            }
            if (voice.gameObject.activeInHierarchy)
                voice.Play();
        }

        /// <summary>Deterministic mono 16-bit PCM synthesis for each office gesture.</summary>
        public static AudioClip Synthesize(string kind)
        {
            if (!Lengths.TryGetValue(kind, out var seconds)) return null;
            var count = Mathf.RoundToInt(Rate * seconds);
            var samples = new float[count];
            const float tau = Mathf.PI * 2f;
            uint noiseState = 115871u;
            var filtered = 0f;

            for (var i = 0; i < count; i++)
            {
                var t = (float)i / Rate;
                var u = (float)i / count;
                var sample = 0f;
                if (kind == "fan")
                {
                    sample = (0.36f * Mathf.Sin(tau * 49f * u) + 0.16f * Mathf.Sin(tau * 98f * u) + 0.08f * Mathf.Sin(tau * 197f * u)
                        + 0.04f * Mathf.Sin(tau * 331f * u) + 0.023f * Mathf.Sin(tau * 557f * u)) * (0.93f - 0.07f * Mathf.Cos(tau * 3f * u));
                }
                else if (kind == "ambience")
                {
                    unchecked { noiseState = noiseState * 1664525u + 1013904223u; }
                    var rawN = noiseState / 2147483648f - 1f;
                    filtered = 0.94f * filtered + 0.06f * rawN;
                    var hvac = (0.15f * Mathf.Sin(tau * 80f * u) + 0.08f * Mathf.Sin(tau * 160f * u) + 0.035f * Mathf.Sin(tau * 319f * u))
                        * (0.86f + 0.14f * Mathf.Cos(tau * 2f * u));
                    var airEnv = 0.5f - 0.5f * Mathf.Cos(tau * u);
                    var air = filtered * 0.42f * (0.55f + 0.45f * airEnv);
                    var taps = 0f;
                    foreach (var tapAt in new[] { 0.19f, 0.27f, 0.68f, 1.14f, 1.23f })
                    {
                        var dt = t - tapAt;
                        if (dt >= 0f && dt < 0.036f)
                            taps += (0.055f * filtered + 0.038f * Mathf.Sin(tau * 1120f * dt)) * Mathf.Exp(-dt * 145f);
                    }
                    sample = hvac + air + taps;
                }
                else
                {
                    unchecked { noiseState = noiseState * 1664525u + 1013904223u; }
                    var noise = noiseState / 2147483648f - 1f;
                    filtered = 0.72f * filtered + 0.28f * noise;
                    switch (kind)
                    {
                        case "key":
                            sample = (0.54f * filtered + 0.33f * Mathf.Sin(tau * 1260f * t)) * Mathf.Exp(-t * 160f);
                            break;
                        case "coffee":
                            var pump = 0.13f * Mathf.Sin(tau * (82f * t + 0.08f * Mathf.Sin(tau * 5f * t)));
                            var cEnv = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.35f);
                            sample = (0.54f * filtered + pump) * cEnv + 0.08f * Mathf.Sin(tau * 1180f * t) * Mathf.Exp(-t * 32f) * Mathf.Sin(Mathf.PI * u);
                            break;
                        case "sofa":
                            var sEnv = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.35f) * Mathf.Exp(-u * 2.2f);
                            sample = (0.56f * filtered + 0.15f * Mathf.Sin(tau * 68f * t)) * sEnv;
                            break;
                        case "snack":
                            var atk1 = Mathf.Min(1f, t / 0.014f);
                            sample = 0.36f * atk1 * Mathf.Sin(tau * (490f * t + 540f * t * t)) * Mathf.Exp(-24f * t);
                            if (t > 0.14f) sample += 0.22f * Note(t - 0.14f, 780f, 28f);
                            break;
                        case "place":
                            sample = (0.36f * Mathf.Sin(tau * 310f * t) + 0.19f * filtered) * Mathf.Exp(-t * 48f);
                            break;
                        case "rotate":
                            sample = (0.28f * Mathf.Sin(tau * 810f * t) + 0.13f * noise) * Mathf.Exp(-t * 113f);
                            break;
                        case "payment":
                            sample = Note(t, 554.37f, 13f) * 0.38f + Note(t - 0.09f, 830.61f, 13f) * 0.32f;
                            break;
                        case "fault":
                            sample = Note(t, 440f, 14f) * 0.4f + Note(t - 0.20f, 349.23f, 13f) * 0.30f;
                            break;
                        case "step_wood":
                            sample = (0.42f * Mathf.Sin(tau * 195f * t) + 0.19f * Mathf.Sin(tau * 390f * t) + 0.24f * filtered) * Mathf.Exp(-t * 58f);
                            break;
                        case "step_concrete":
                            var hp = noise - filtered;
                            sample = (0.36f * hp + 0.28f * Mathf.Sin(tau * 640f * t) + 0.16f * Mathf.Sin(tau * 1120f * t)) * Mathf.Exp(-t * 92f);
                            break;
                        case "step_carpet":
                            sample = (0.48f * filtered + 0.20f * Mathf.Sin(tau * 95f * t)) * Mathf.Sin(Mathf.PI * u) * Mathf.Exp(-u * 2.6f);
                            break;
                        case "step_stone":
                            sample = (0.32f * Mathf.Sin(tau * 1580f * t) + 0.20f * Mathf.Sin(tau * 2420f * t) + 0.22f * (noise - filtered)) * Mathf.Exp(-t * 105f);
                            if (t > 0.022f)
                                sample += 0.11f * Mathf.Sin(tau * 1340f * (t - 0.022f)) * Mathf.Exp(-(t - 0.022f) * 82f);
                            break;
                    }
                    sample *= Mathf.Min(1f, t / 0.002f) * Mathf.Clamp01((seconds - t - 1f / Rate) / 0.008f);
                }
                samples[i] = Mathf.Clamp(sample, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create($"office_{kind}", count, 1, Rate, false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(samples, 0);
            return clip;
        }

        private static float Note(float t, float hz, float decay)
        {
            if (t < 0f) return 0f;
            var tau = Mathf.PI * 2f;
            return Mathf.Min(1f, t / 0.012f) * Mathf.Exp(-t * decay) * (Mathf.Sin(tau * hz * t) + 0.16f * Mathf.Sin(tau * 2f * hz * t));
        }
    }
}
