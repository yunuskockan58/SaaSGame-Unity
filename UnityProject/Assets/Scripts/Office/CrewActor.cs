using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using SaaSGame.Adapters;
using SaaSGame.Core;

namespace SaaSGame.Office
{
    public enum CrewMood { Calm, Happy, Tired, Stressed, Hungry, Hot, Disturbed }
    public enum CrewAct { None, Think, Stretch, RubEyes, HoldHead, Fan, Cheer, Wave, Phone, CrossArms, Yawn }

    /// <summary>What an employee is doing this frame, as far as their body language cares.</summary>
    public struct CrewMoment
    {
        public bool Working, Walking, Standing, Lounging, CupInHand, Talking, Listening, FounderNear;
        public CrewMood Mood;
        /// <summary>Degrees the walk leans forward: in a hurry or worn out.</summary>
        public float Lean;
    }

    /// <summary>
    /// One employee's body: clothes, hair, face and the gestures laid over the base animation clips.
    /// The rig's bones are all siblings, so gestures work directly in the model's own space.
    /// </summary>
    public class CrewActor : MonoBehaviour
    {
        [NonSerialized] public CrewLook Look;
        [NonSerialized] public CrewAct Act;
        /// <summary>A short heart over the head now and then while things go well.</summary>
        [NonSerialized] public bool ShowsJoy;

        private static Material _paint;
        private static readonly Color MouthInk = new Color(0.36f, 0.16f, 0.14f);

        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        private readonly List<Renderer> _openEyes = new List<Renderer>();
        private readonly List<GameObject> _parts = new List<GameObject>();
        private Transform[] _upperBody;
        private Renderer[] _skins;
        private MeshFilter _mouth;
        private GameObject _lids, _phone;
        private System.Random _dice = new System.Random(1);
        private float _time, _actTime, _actLength, _rest = 3f, _blink = 2f, _joy = 12f, _waveRest;
        private float _leftGain, _rightGain;

        private void Collect()
        {
            if (_skins != null) return;
            _skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer skin in _skins)
                foreach (var bone in skin.bones)
                    if (bone != null) _bones[bone.name.Split('_')[0]] = bone;
            foreach (var r in _skins)
                if (r.name.StartsWith("Goz", StringComparison.Ordinal) || r.name.StartsWith("Parilti", StringComparison.Ordinal)) _openEyes.Add(r);
            _upperBody = new[] { Bone("Body"), Bone("Head"), Bone("UpperL"), Bone("LowerL"), Bone("HandL"), Bone("UpperR"), Bone("LowerR"), Bone("HandR") };
        }

        public Transform Bone(string name)
        {
            Collect();
            return _bones.TryGetValue(name, out var bone) ? bone : null;
        }

        // ---------------------------------------------------------------- looks

        public void Dress(CrewLook look, int seed)
        {
            Collect();
            Look = look;
            _dice = new System.Random(seed);
            _rest = 2f + (float)_dice.NextDouble() * 6f;
            _joy = 4f + (float)_dice.NextDouble() * 20f;
            foreach (var part in _parts) NodeHelpers.SafeDestroy(part);
            _parts.Clear();
            _phone = null;
            transform.localScale = new Vector3(look.Build.x, look.Build.y, look.Build.x);

            var bareArms = look.Top == CrewTop.Tee;
            var open = look.Top == CrewTop.Jacket || look.Top == CrewTop.Vest;
            var torso = look.Top == CrewTop.Shirt ? Color.Lerp(look.TopColor, Color.white, 0.55f) : look.TopColor;
            var seam = Color.Lerp(torso, Color.black, 0.26f);
            foreach (var r in _skins)
            {
                var n = r.name;
                bool Is(string prefix) => n.StartsWith(prefix, StringComparison.Ordinal);
                var stays = true;
                Color? paint = null;
                if (Is("Dalga sac") || Is("Sac arkasi")) { stays = look.Hair == CrewHair.Curly; paint = look.HairColor; }
                else if (Is("Kas")) paint = Color.Lerp(look.HairColor, Color.black, 0.15f);
                else if (Is("Gulumseme")) stays = false;
                else if (Is("Kulak ici") || Is("Yanak")) paint = Color.Lerp(look.Skin, new Color(0.78f, 0.34f, 0.27f), 0.34f);
                else if (Is("Kafa") || Is("Boyun") || Is("Burun") || Is("Kulak") || Is("Hand")) paint = look.Skin;
                else if (Is("Lower")) paint = bareArms ? look.Skin : look.Top == CrewTop.Vest ? look.Inner : torso;
                else if (Is("Upper")) paint = look.Top == CrewTop.Vest ? look.Inner : torso;
                else if (Is("Ceket")) paint = torso;
                else if (Is("Yaka")) { stays = open; paint = seam; }
                else if (Is("Tisort")) { stays = open; paint = look.Inner; }
                else if (Is("Bez rozet")) stays = look.Top == CrewTop.Jacket;
                else if (Is("Kalca") || Is("Thigh") || Is("Shin")) paint = look.Pants;
                else if (Is("Ayakkabi")) paint = look.Shoes;
                else if (Is("Spor bant")) paint = Color.Lerp(look.Shoes, look.Shoes.grayscale > 0.5f ? Color.black : Color.white, 0.55f);
                r.enabled = stays;
                if (paint.HasValue) NodeHelpers.SetGltfTint(r, paint.Value);
            }

            var head = Bone("Head");
            var body = Bone("Body");
            Part("Hair", head, CrewMeshes.Hair(look.Hair), look.HairColor);
            Part("Beard", head, CrewMeshes.Beard(look.Beard), Color.Lerp(look.HairColor, look.Skin, 0.12f));
            if (look.Extra == CrewExtra.Glasses) Part("Glasses", head, CrewMeshes.Glasses, look.ExtraColor);
            if (look.Extra == CrewExtra.Headset)
                Part("Headset", head, CrewMeshes.Headset(look.Hair == CrewHair.Afro ? 0.058f : look.Hair == CrewHair.Crop || look.Hair == CrewHair.Balding ? 0f : 0.030f), new Color(0.16f, 0.18f, 0.22f));
            if (look.Top == CrewTop.Sweater || look.Top == CrewTop.Tee) Part("Collar", body, CrewMeshes.Collar, seam);
            if (look.Top == CrewTop.Shirt)
            {
                Part("Collar", body, CrewMeshes.Collar, Color.Lerp(torso, Color.white, 0.6f));
                Part("Tie", body, CrewMeshes.Tie, Color.Lerp(look.TopColor, Color.black, 0.25f));
            }
            var ink = look.Beard == CrewBeard.Full || look.Skin.grayscale < 0.45f ? Color.Lerp(MouthInk, new Color(0.86f, 0.50f, 0.45f), 0.75f) : MouthInk;
            _mouth = Part("Mouth", head, CrewMeshes.Mouth(0), ink).GetComponent<MeshFilter>();
            _lids = Part("ClosedEyes", head, CrewMeshes.ClosedEyes, new Color(0.09f, 0.06f, 0.055f));
            _lids.SetActive(false);
        }

        private GameObject Part(string name, Transform bone, Mesh mesh, Color color)
        {
            if (mesh == null || bone == null) return null;
            if (_paint == null)
            {
                _paint = NodeHelpers.CreateStandardMaterial(Color.white, 0f, 0.32f);
                _paint.hideFlags = HideFlags.HideAndDontSave;
            }
            var go = new GameObject("Crew" + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(bone, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _paint;
            r.shadowCastingMode = name == "Hair" ? ShadowCastingMode.On : ShadowCastingMode.Off;
            NodeHelpers.SetGltfTint(r, color);
            _parts.Add(go);
            return go;
        }

        // ---------------------------------------------------------------- mood

        public static CrewMood MoodOf(Dictionary<string, object> needs, string complaint)
        {
            if (needs == null || needs.Count == 0) return CrewMood.Calm;
            var stress = needs.GetDouble("stress", 22.0);
            var energy = needs.GetDouble("energy", 82.0);
            if (stress >= 68.0) return CrewMood.Stressed;
            if (energy <= 34.0) return CrewMood.Tired;
            if (needs.GetDouble("hunger", 18.0) >= 70.0) return CrewMood.Hungry;
            if (complaint == "heat" || complaint == "both") return CrewMood.Hot;
            if (complaint == "noise") return CrewMood.Disturbed;
            return needs.GetDouble("motivation", 65.0) >= 64.0 && stress <= 40.0 && energy >= 50.0 ? CrewMood.Happy : CrewMood.Calm;
        }

        // ---------------------------------------------------------------- gestures

        public void Begin(CrewAct act, float seconds)
        {
            Act = act;
            _actTime = 0f;
            _actLength = seconds;
        }

        private void Choose(in CrewMoment now)
        {
            var roll = _dice.NextDouble();
            if (now.Working)
            {
                switch (now.Mood)
                {
                    case CrewMood.Stressed: Begin(roll < 0.65 ? CrewAct.HoldHead : CrewAct.RubEyes, 3.4f); break;
                    case CrewMood.Tired: Begin(roll < 0.5 ? CrewAct.Yawn : CrewAct.RubEyes, 2.8f); break;
                    case CrewMood.Hot: Begin(CrewAct.Fan, 3.2f); break;
                    case CrewMood.Disturbed: Begin(roll < 0.6 ? CrewAct.HoldHead : CrewAct.Think, 2.6f); break;
                    default: Begin(roll < 0.62 ? CrewAct.Think : CrewAct.Stretch, roll < 0.62 ? 3.6f : 2.8f); break;
                }
            }
            else if (now.Standing && !now.CupInHand && !now.Talking && !now.Listening)
            {
                if (now.Mood == CrewMood.Tired) Begin(CrewAct.Yawn, 2.8f);
                else if (now.Mood == CrewMood.Hot) Begin(CrewAct.Fan, 3.2f);
                else Begin(roll < 0.5 ? CrewAct.Phone : roll < 0.8 ? CrewAct.CrossArms : CrewAct.Stretch, roll < 0.8 ? 7f : 2.8f);
            }
        }

        private bool Fits(in CrewMoment now)
        {
            if (Act == CrewAct.Cheer) return !now.CupInHand;
            if (Act == CrewAct.Wave) return !now.Working;
            if (Act == CrewAct.Phone || Act == CrewAct.CrossArms) return now.Standing && !now.CupInHand && !now.Talking && !now.Listening;
            return now.Working || now.Standing && !now.CupInHand && !now.Talking && !now.Listening;
        }

        /// <summary>Call right after the animation clip has posed the rig. Real seconds: gestures do not race at 8x.</summary>
        public void Pose(in CrewMoment now, float seconds)
        {
            if (Look == null || Bone("Head") == null) return;
            _time += seconds;
            _waveRest -= seconds;
            if (now.FounderNear && _waveRest <= 0f && !now.Working && !now.Lounging)
            {
                _waveRest = 50f + (float)_dice.NextDouble() * 40f;
                Begin(CrewAct.Wave, 1.9f);
            }
            if (Act != CrewAct.None)
            {
                _actTime += seconds;
                // Something changed: leave the pose quickly instead of snapping out of it.
                if (!Fits(now)) _actLength = Mathf.Min(_actLength, _actTime + 0.25f);
                if (_actTime >= _actLength)
                {
                    Act = CrewAct.None;
                    _rest = (now.Mood == CrewMood.Calm || now.Mood == CrewMood.Happy ? 9f : 5f) + (float)_dice.NextDouble() * 9f;
                }
            }
            else if (now.Working || now.Standing)
            {
                _rest -= seconds;
                if (_rest <= 0f) { _rest = 6f; Choose(now); }
            }

            var gain = Act == CrewAct.None ? 0f
                : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_actTime / 0.45f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_actLength - _actTime) / 0.45f));
            Posture(now);
            Gesture(gain);
            Conversation(now, seconds);
            Face(now, gain, seconds);

            var phone = Act == CrewAct.Phone && gain > 0.15f;
            if (phone && _phone == null)
            {
                _phone = Part("Phone", Bone("HandR"), CrewMeshes.Phone, new Color(0.12f, 0.14f, 0.18f));
            }
            if (_phone != null)
            {
                _phone.SetActive(phone);
                if (phone)
                {
                    var hand = Bone("HandR");
                    var rig = hand.parent;
                    _phone.transform.SetPositionAndRotation(
                        rig.TransformPoint(hand.localPosition + new Vector3(0f, 0.035f, 0.025f)),
                        rig.rotation * Quaternion.Euler(-35f, 0f, 0f));
                }
            }
        }

        /// <summary>Only the current gesture, for a body that keeps its own clothes and face: the founder.</summary>
        public void Overlay(float seconds)
        {
            if (Act == CrewAct.None || Bone("Head") == null) return;
            _actTime += seconds;
            if (_actTime >= _actLength) { Act = CrewAct.None; return; }
            Gesture(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_actTime / 0.45f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_actLength - _actTime) / 0.45f)));
        }

        private void Posture(in CrewMoment now)
        {
            if (now.Lounging) return;
            if (now.Walking) Bend(now.Lean, 0f, 0f);
            var low = now.Mood == CrewMood.Tired || now.Mood == CrewMood.Stressed;
            if (low)
            {
                Bend(now.Working ? 4f : 9f, 0f, 0f);
                Nod(10f);
            }
            else if (now.Standing && Act != CrewAct.Stretch)
            {
                // Weight slowly moves from one leg to the other.
                Bend(0f, 0f, 2.2f * Mathf.Sin(_time * 0.9f));
            }
            else if (now.Walking && now.Mood == CrewMood.Happy)
            {
                Bend(-2.5f, 0f, 1.6f * Mathf.Sin(_time * 7f));
            }
        }

        private void Gesture(float w)
        {
            if (w <= 0f) return;
            var beat = _actTime;
            switch (Act)
            {
                case CrewAct.Think:
                    Nod(-9f * w, 12f * w * Mathf.Sin(beat * 0.9f), 6f * w);
                    Reach("R", FromHead(Side("R") * 0.045f, 0.015f, 0.165f), w);
                    break;
                case CrewAct.Stretch:
                    Bend(-9f * w, 0f, 3f * w * Mathf.Sin(beat * 2f));
                    Nod(-10f * w);
                    Reach("L", FromShoulder("L", 0.09f, 0.335f, -0.01f), w, 0.25f);
                    Reach("R", FromShoulder("R", 0.09f, 0.335f, -0.01f), w, 0.25f);
                    break;
                case CrewAct.Yawn:
                    Nod(-13f * w);
                    Bend(-4f * w, 0f, 0f);
                    Reach("R", FromHead(Side("R") * 0.02f, 0.095f, 0.205f), w);
                    Reach("L", FromShoulder("L", 0.18f, 0.20f, 0.02f), w, 0.2f);
                    break;
                case CrewAct.RubEyes:
                    Nod(12f * w);
                    var rub = 0.012f * Mathf.Sin(beat * 11f);
                    Reach("L", FromHead(Side("L") * 0.075f, 0.175f + rub, 0.195f), w);
                    Reach("R", FromHead(Side("R") * 0.075f, 0.175f - rub, 0.195f), w);
                    break;
                case CrewAct.HoldHead:
                    Bend(5f * w, 0f, 0f);
                    Nod(15f * w, 7f * w * Mathf.Sin(beat * 2.6f));
                    Reach("L", FromHead(Side("L") * 0.205f, 0.185f, 0.065f), w, 0.28f);
                    Reach("R", FromHead(Side("R") * 0.205f, 0.185f, 0.065f), w, 0.28f);
                    break;
                case CrewAct.Fan:
                    Nod(-7f * w, -8f * w);
                    Reach("R", FromHead(Side("R") * (0.10f + 0.035f * Mathf.Sin(beat * 13f)), 0.06f, 0.22f), w, 0.22f);
                    break;
                case CrewAct.Cheer:
                    var pump = 0.045f * Mathf.Sin(beat * 12f);
                    Nod(-9f * w);
                    Bend(-5f * w, 0f, 0f);
                    Reach("L", FromShoulder("L", 0.13f, 0.30f + pump, 0.05f), w, 0.25f);
                    Reach("R", FromShoulder("R", 0.13f, 0.30f - pump, 0.05f), w, 0.25f);
                    break;
                case CrewAct.Wave:
                    Reach("L", FromShoulder("L", 0.17f + 0.065f * Mathf.Sin(beat * 11f), 0.27f, 0.07f), w, 0.22f);
                    break;
                case CrewAct.Phone:
                    Nod(17f * w);
                    Reach("R", FromShoulder("R", -0.075f, -0.045f, 0.225f), w);
                    Reach("L", FromShoulder("L", -0.085f, -0.075f + 0.006f * Mathf.Sin(beat * 9f), 0.215f), w);
                    break;
                case CrewAct.CrossArms:
                    Reach("L", FromShoulder("L", -0.215f, -0.135f, 0.150f), w, 0.16f);
                    Reach("R", FromShoulder("R", -0.215f, -0.165f, 0.175f), w, 0.16f);
                    break;
            }
        }

        private void Conversation(in CrewMoment now, float seconds)
        {
            var step = seconds * 3.2f;
            _leftGain = Mathf.MoveTowards(_leftGain, now.Talking ? 1f : 0f, step);
            _rightGain = Mathf.MoveTowards(_rightGain, now.Talking && !now.CupInHand && !now.Lounging ? 1f : 0f, step);
            if (_leftGain > 0f)
                Reach("L", FromShoulder("L", 0.055f + 0.05f * Mathf.Sin(_time * 2.9f), -0.10f + 0.075f * Mathf.Sin(_time * 4.3f), 0.215f), Mathf.SmoothStep(0f, 1f, _leftGain));
            if (_rightGain > 0f)
                Reach("R", FromShoulder("R", 0.055f + 0.05f * Mathf.Sin(_time * 3.3f + 1.2f), -0.10f + 0.075f * Mathf.Sin(_time * 3.7f + 2f), 0.215f), Mathf.SmoothStep(0f, 1f, _rightGain));
            if (now.Talking) Nod(3f * Mathf.Sin(_time * 4.3f), 5f * Mathf.Sin(_time * 1.7f));
            else if (now.Listening) Nod(5f * Mathf.Max(0f, Mathf.Sin(_time * 3.1f)));
        }

        private void Face(in CrewMoment now, float gain, float seconds)
        {
            var mood = Act == CrewAct.Cheer || Act == CrewAct.Wave || now.Mood == CrewMood.Happy ? 1
                : now.Mood == CrewMood.Calm ? 0 : -1;
            var wide = Act == CrewAct.Yawn && gain > 0.5f || Act == CrewAct.Cheer && gain > 0.5f || now.Talking && Mathf.Sin(_time * 13f) + Mathf.Sin(_time * 7.3f) > 0.2f;
            _mouth.sharedMesh = wide ? CrewMeshes.OpenMouth : CrewMeshes.Mouth(mood);

            _blink -= seconds;
            if (_blink <= -0.13f) _blink = (now.Mood == CrewMood.Tired ? 1.1f : 2.2f) + (float)_dice.NextDouble() * 2.6f;
            var shut = _blink <= 0f || gain > 0.5f && (Act == CrewAct.Yawn || Act == CrewAct.Stretch || Act == CrewAct.RubEyes);
            if (_lids.activeSelf != shut)
            {
                _lids.SetActive(shut);
                foreach (var eye in _openEyes) eye.enabled = !shut;
            }

            _joy -= seconds;
            if (_joy <= -2.6f) _joy = 24f + (float)_dice.NextDouble() * 26f;
            ShowsJoy = _joy <= 0f && now.Mood == CrewMood.Happy;
        }

        // ---------------------------------------------------------------- rig

        private float Side(string arm) => Mathf.Sign(Bone("Upper" + arm).localPosition.x);

        private Vector3 FromHead(float x, float y, float z)
        {
            var head = Bone("Head");
            return head.localPosition + head.localRotation * new Vector3(x, y, z);
        }

        /// <summary>x points away from the body on either side.</summary>
        private Vector3 FromShoulder(string arm, float x, float y, float z) => Bone("Upper" + arm).localPosition + new Vector3(Side(arm) * x, y, z);

        private void Nod(float pitch, float yaw = 0f, float roll = 0f)
        {
            var head = Bone("Head");
            head.localRotation = Quaternion.Euler(pitch, yaw, roll) * head.localRotation;
        }

        /// <summary>Leans everything above the hips.</summary>
        private void Bend(float pitch, float yaw, float roll)
        {
            var pivot = Bone("Body").localPosition;
            var turn = Quaternion.Euler(pitch, yaw, roll);
            foreach (var bone in _upperBody)
            {
                bone.localPosition = pivot + turn * (bone.localPosition - pivot);
                bone.localRotation = turn * bone.localRotation;
            }
        }

        /// <summary>Brings a hand to a point and bends the elbow outwards on the way.</summary>
        private void Reach(string arm, Vector3 target, float weight, float elbowOut = 0.12f)
        {
            Transform upper = Bone("Upper" + arm), lower = Bone("Lower" + arm), hand = Bone("Hand" + arm);
            Vector3 s = upper.localPosition, e = lower.localPosition, h = hand.localPosition;
            float a = (e - s).magnitude, b = (h - e).magnitude;
            if (weight <= 0f || a < 0.001f || b < 0.001f) return;
            var hint = Vector3.Lerp(e, s + new Vector3(Side(arm) * elbowOut, -0.16f, -0.03f), weight);
            var to = Vector3.Lerp(h, target, weight) - s;
            var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.002f);
            var along = to.normalized;
            var cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var outwards = Vector3.ProjectOnPlane(hint - s, along).normalized;
            var elbow = s + along * (a * cos) + outwards * (a * Mathf.Sqrt(1f - cos * cos));
            var wrist = s + along * d;
            upper.localRotation = Quaternion.FromToRotation(e - s, elbow - s) * upper.localRotation;
            var swing = Quaternion.FromToRotation(h - e, wrist - elbow);
            lower.localPosition = elbow;
            lower.localRotation = swing * lower.localRotation;
            hand.localPosition = wrist;
            hand.localRotation = swing * hand.localRotation;
        }
    }
}
