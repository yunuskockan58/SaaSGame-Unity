using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.UI;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.Office
{
    /// <summary>
    /// Smooth isometric tycoon camera controller with exponential damping,
    /// zoom-to-cursor on y=0 plane, middle-drag orbit, right-drag pan vs short right-click,
    /// Q/E rotation, WASD/Arrow pan, Home/C reset, focus-aware input suppression,
    /// and first-person [V] POV movement/look helpers.
    /// </summary>
    public class OfficeCamera
    {
        public const float CamNear = 0.25f;
        public const float CamFar = 260f;
        public const float DefaultFov = 35f;
        public const float DefaultYaw = 45f * Mathf.Deg2Rad;
        public const float DefaultPitch = 36f * Mathf.Deg2Rad;
        public const float DefaultDistance = 36f;
        public const float MinPitch = 26f * Mathf.Deg2Rad;
        public const float MaxPitch = 72f * Mathf.Deg2Rad;
        public const float MinZoom = 1.6f;

        public const float PanSmooth = 14f;
        public const float RotSmooth = 16f;
        public const float ZoomSmooth = 11.5f;

        public const float KeyPanSpeed = 0.88f;
        public const float KeyPanFastMult = 2.1f;
        public const float KeyRotSpeed = 95f * Mathf.Deg2Rad;
        public const float KeyRotTap = 45f * Mathf.Deg2Rad;
        public const float KeyRotHoldDelay = 0.14f;

        public const float OrbitYawSens = 0.0065f;
        public const float OrbitPitchSens = 0.0052f;
        public const float ZoomStep = 1.12f;
        public const float RightDragThreshold = 6f;

        public const float PovEyeHeight = 1.58f;
        public const float PovDefaultPitch = -0.11f;
        public const float PovMinPitch = -0.85f;
        public const float PovMaxPitch = 0.55f;
        public const float PovMoveSpeed = 1.8f;
        public const float PovKeyTurnSpeed = 1f;
        public const float PovMouseYawSens = 0.0045f;
        public const float PovMousePitchSens = 0.0045f;
        public const float PovBobAmp = 0.022f;
        public const float PovBobFreq = 8f;
        public const float PovBobReturnSpeed = 0.15f;

        [NonSerialized] public Vector3 Center = Vector3.zero;
        [NonSerialized] public Vector3 TargetCenter = Vector3.zero;
        [NonSerialized] public Vector3 Origin = Vector3.zero;

        [NonSerialized] public float Yaw = DefaultYaw;
        [NonSerialized] public float TargetYaw = DefaultYaw;
        [NonSerialized] public float Pitch = DefaultPitch;
        [NonSerialized] public float TargetPitch = DefaultPitch;
        [NonSerialized] public float OrbitDistance = DefaultDistance;

        [NonSerialized] public float CurrentSize = 13.5f;
        [NonSerialized] public float TargetSize = 13.5f;

        [NonSerialized] public float DefaultYawSaved = DefaultYaw;
        [NonSerialized] public float DefaultPitchSaved = DefaultPitch;
        [NonSerialized] public float DefaultSizeSaved = 13.5f;

        [NonSerialized] public bool Dragging;
        [NonSerialized] public bool RightDown;
        [NonSerialized] public bool RightDragged;
        [NonSerialized] public Vector2 RightStart = Vector2.zero;

        [NonSerialized] public float PovYaw;
        [NonSerialized] public float PovPitch = PovDefaultPitch;
        [NonSerialized] public float PovBobPhase;
        [NonSerialized] public float PovVOffset;
        [NonSerialized] public bool PovLookDragging;

        private float _keyRotHeld;
        private bool _initialized;
        private Vector3 _lastAppliedPos = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        private float _lastAppliedSize = -1f;
        private Vector2 _lastMousePos = Vector2.zero;
        private bool _hasLastMousePos;

        public static bool IsTextInputFocused()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var selected = es.currentSelectedGameObject;
            if (selected == null) return false;
            var tmp = selected.GetComponent<TMP_InputField>() ?? selected.GetComponentInParent<TMP_InputField>();
            if (tmp != null && tmp.isFocused) return true;
            var legacy = selected.GetComponent<InputField>() ?? selected.GetComponentInParent<InputField>();
            return legacy != null && legacy.isFocused;
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static Vector3 OffsetFromAngles(float yRad, float pRad, float dist)
        {
            var cosP = Mathf.Cos(pRad);
            return new Vector3(Mathf.Sin(yRad) * cosP, Mathf.Sin(pRad), Mathf.Cos(yRad) * cosP) * dist;
        }

        private static float PerspectiveDistance(Camera iso, float viewSize)
        {
            var effFov = Mathf.Clamp(iso.fieldOfView, 15f, 75f);
            return Mathf.Max(viewSize / (2f * Mathf.Tan(effFov * 0.5f * Mathf.Deg2Rad)), 0.5f);
        }

        private static void EnsureClipPlanes(Camera cam)
        {
            cam.nearClipPlane = CamNear;
            cam.farClipPlane = CamFar;
        }

        private void Apply(Camera iso)
        {
            EnsureClipPlanes(iso);
            iso.orthographicSize = CurrentSize;
            if (!iso.orthographic)
                OrbitDistance = PerspectiveDistance(iso, CurrentSize);
            iso.transform.position = Center + OffsetFromAngles(Yaw, Pitch, OrbitDistance);
            iso.transform.LookAt(Center, Vector3.up);
            _lastAppliedPos = iso.transform.position;
            _lastAppliedSize = CurrentSize;
        }

        private void SyncIfExternal(Camera iso)
        {
            if (!_initialized)
            {
                Reset(iso, Center, true);
                return;
            }
            var posChanged = (iso.transform.position - _lastAppliedPos).sqrMagnitude > 0.0001f;
            var sizeChanged = Mathf.Abs(iso.orthographicSize - _lastAppliedSize) > 0.0001f;
            if (!posChanged && !sizeChanged) return;

            if (posChanged)
            {
                var offset = iso.transform.position - Center;
                var dist = offset.magnitude;
                if (dist >= 0.05f)
                {
                    OrbitDistance = dist;
                    var dir = offset / dist;
                    Pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(dir.y, -0.999f, 0.999f)), MinPitch, MaxPitch);
                    Yaw = Mathf.Atan2(dir.x, dir.z);
                    TargetYaw = Yaw;
                    TargetPitch = Pitch;
                }
                TargetCenter = Center;
                _lastAppliedPos = iso.transform.position;
            }
            if (sizeChanged)
            {
                CurrentSize = Mathf.Max(iso.orthographicSize, 0.5f);
                TargetSize = CurrentSize;
                if (!iso.orthographic) OrbitDistance = PerspectiveDistance(iso, CurrentSize);
                _lastAppliedSize = CurrentSize;
            }
        }

        public void ConfigureIso(Camera iso, Vector3 focus, float zoomSize, float yawDeg = 45f, float pitchDeg = 36f, float distance = DefaultDistance)
        {
            iso.orthographic = false;
            iso.fieldOfView = DefaultFov;
            EnsureClipPlanes(iso);
            var yRad = yawDeg * Mathf.Deg2Rad;
            var pRad = Mathf.Clamp(pitchDeg * Mathf.Deg2Rad, MinPitch, MaxPitch);
            var clampedSize = Mathf.Max(zoomSize, MinZoom);
            iso.orthographicSize = clampedSize;
            var effDist = PerspectiveDistance(iso, clampedSize);
            iso.transform.position = focus + OffsetFromAngles(yRad, pRad, effDist);
            iso.transform.LookAt(focus, Vector3.up);
            Reset(iso, focus, true);
        }

        public void Reset(Camera iso, Vector3 focus, bool snap = true)
        {
            EnsureClipPlanes(iso);
            Origin = focus;
            Dragging = false;
            RightDown = false;
            RightDragged = false;
            _keyRotHeld = 0f;
            _hasLastMousePos = false;

            var offset = iso.transform.position - focus;
            var dist = offset.magnitude;
            if (dist < 0.05f)
            {
                dist = DefaultDistance;
                offset = OffsetFromAngles(DefaultYaw, DefaultPitch, dist);
            }
            var dir = offset / dist;
            var parsedPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(dir.y, -0.999f, 0.999f)), MinPitch, MaxPitch);
            var parsedYaw = Mathf.Atan2(dir.x, dir.z);
            var parsedSize = Mathf.Max(iso.orthographicSize, MinZoom);

            OrbitDistance = dist;
            DefaultYawSaved = parsedYaw;
            DefaultPitchSaved = parsedPitch;
            DefaultSizeSaved = parsedSize;

            TargetCenter = focus;
            TargetYaw = parsedYaw;
            TargetPitch = parsedPitch;
            TargetSize = parsedSize;

            if (snap || !_initialized)
            {
                Center = focus;
                Yaw = parsedYaw;
                Pitch = parsedPitch;
                CurrentSize = parsedSize;
                _initialized = true;
                Apply(iso);
            }
        }

        public void ResetHome(Camera iso, bool snap = false)
        {
            SyncIfExternal(iso);
            TargetCenter = Origin;
            TargetYaw = DefaultYawSaved;
            TargetPitch = DefaultPitchSaved;
            TargetSize = DefaultSizeSaved;
            if (snap)
            {
                Center = TargetCenter;
                Yaw = TargetYaw;
                Pitch = TargetPitch;
                CurrentSize = TargetSize;
                Apply(iso);
            }
        }

        public Dictionary<string, object> SnapshotState()
        {
            if (!_initialized) return new Dictionary<string, object>();
            return new Dictionary<string, object>
            {
                ["center"] = TargetCenter,
                ["yaw"] = TargetYaw,
                ["pitch"] = TargetPitch,
                ["size"] = TargetSize,
            };
        }

        public bool RestoreState(Camera iso, Dictionary<string, object> snap)
        {
            if (snap == null || snap.Count == 0 || !snap.TryGetValue("center", out var cObj) || cObj is not Vector3 c)
                return false;
            iso.orthographic = false;
            iso.fieldOfView = DefaultFov;
            EnsureClipPlanes(iso);
            Center = c;
            TargetCenter = c;
            Yaw = (float)snap.GetDouble("yaw", DefaultYaw);
            TargetYaw = Yaw;
            Pitch = Mathf.Clamp((float)snap.GetDouble("pitch", DefaultPitch), MinPitch, MaxPitch);
            TargetPitch = Pitch;
            CurrentSize = Mathf.Max((float)snap.GetDouble("size", DefaultSizeSaved), MinZoom);
            TargetSize = CurrentSize;
            Dragging = false;
            RightDown = false;
            RightDragged = false;
            _keyRotHeld = 0f;
            _hasLastMousePos = false;
            _initialized = true;
            Apply(iso);
            return true;
        }

        public void RotateView(Camera iso, float yawDelta, float pitchDelta = 0f, bool snap = false)
        {
            SyncIfExternal(iso);
            TargetYaw += yawDelta;
            TargetPitch = Mathf.Clamp(TargetPitch + pitchDelta, MinPitch, MaxPitch);
            if (snap)
            {
                Yaw = TargetYaw;
                Pitch = TargetPitch;
            }
            else
            {
                Yaw += yawDelta * 0.35f;
                Pitch = Mathf.Clamp(Pitch + pitchDelta * 0.35f, MinPitch, MaxPitch);
            }
            Apply(iso);
        }

        private static int ExpandCount(Dictionary<string, object> layout)
        {
            if (layout == null) return 0;
            return layout.GetDict("wings").Count + layout.GetDict("plots").Count;
        }

        private static float MaxZoom(Dictionary<string, object> layout)
        {
            return Mathf.Min(46f + ExpandCount(layout) * 5f, 68f);
        }

        private Vector3 ClampTarget(Vector3 raw, Dictionary<string, object> layout)
        {
            var extra = Mathf.Min(ExpandCount(layout) * 2.5f, 12f);
            return new Vector3(
                Mathf.Clamp(raw.x, -24f - extra, 36f + extra),
                Origin.y,
                Mathf.Clamp(raw.z, -20f - extra, 36f + extra));
        }

        private static void GroundAxes(float yRad, out Vector3 right, out Vector3 forward)
        {
            right = new Vector3(Mathf.Cos(yRad), 0f, -Mathf.Sin(yRad));
            forward = new Vector3(-Mathf.Sin(yRad), 0f, -Mathf.Cos(yRad));
        }

        private Vector3 GroundHit(Camera iso, Vector2 screenPos)
        {
            if (Screen.width <= 1 || Screen.height <= 1) return new Vector3(float.PositiveInfinity, 0f, 0f);
            var ray = iso.ScreenPointToRay(screenPos);
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return new Vector3(float.PositiveInfinity, 0f, 0f);
            var t = (Origin.y - ray.origin.y) / ray.direction.y;
            if (t < 0f || t > 400f) return new Vector3(float.PositiveInfinity, 0f, 0f);
            return ray.origin + ray.direction * t;
        }

        public void FocusPoint(Camera iso, Vector3 targetPos, Dictionary<string, object> layout = null, bool snap = true)
        {
            SyncIfExternal(iso);
            TargetCenter = ClampTarget(new Vector3(targetPos.x, Origin.y, targetPos.z), layout);
            if (snap)
            {
                Center = TargetCenter;
                Apply(iso);
            }
        }

        public void PanView(Camera iso, float rightDelta, float forwardDelta, Dictionary<string, object> layout = null, bool snap = false)
        {
            SyncIfExternal(iso);
            GroundAxes(Yaw, out var right, out var forward);
            var move = right * rightDelta + forward * forwardDelta;
            TargetCenter = ClampTarget(TargetCenter + move, layout);
            Center = snap ? TargetCenter : ClampTarget(Center + move * 0.45f, layout);
            Apply(iso);
        }

        private void ApplyZoom(Camera iso, float direction, Dictionary<string, object> layout, Vector2? cursorPos = null)
        {
            SyncIfExternal(iso);
            var maxSize = MaxZoom(layout);
            var oldTarget = TargetSize;
            var newTarget = Mathf.Clamp(oldTarget * Mathf.Pow(ZoomStep, direction), MinZoom, maxSize);
            if (cursorPos.HasValue && !Mathf.Approximately(newTarget, oldTarget))
            {
                var hit = GroundHit(iso, cursorPos.Value);
                if (float.IsFinite(hit.x) && float.IsFinite(hit.y) && float.IsFinite(hit.z)
                    && Vector3.Distance(hit, TargetCenter) < Mathf.Max(CurrentSize * 3f, 48f))
                {
                    var ratio = newTarget / Mathf.Max(oldTarget, 0.001f);
                    var shift = (hit - TargetCenter) * (1f - ratio);
                    var nextTarget = ClampTarget(TargetCenter + new Vector3(shift.x, 0f, shift.z), layout);
                    var actualShift = nextTarget - TargetCenter;
                    TargetCenter = nextTarget;
                    Center = ClampTarget(Center + actualShift * 0.14f, layout);
                }
            }
            TargetSize = newTarget;
            CurrentSize = Mathf.Clamp(Mathf.Lerp(CurrentSize, TargetSize, 0.14f), MinZoom, maxSize);
            Apply(iso);
        }

        public void Tick(Camera iso, float delta, Dictionary<string, object> layout = null)
        {
            if (iso == null || !iso.enabled) return;
            SyncIfExternal(iso);
            var dt = Mathf.Clamp(delta, 0f, 0.1f);

            if (!IsTextInputFocused())
            {
                var rx = ((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) ? 1f : 0f)
                    - ((Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) ? 1f : 0f);
                var fy = ((Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1f : 0f)
                    - ((Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1f : 0f);
                if (rx != 0f || fy != 0f)
                {
                    var dir = new Vector2(rx, fy).normalized;
                    var mult = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? KeyPanFastMult : 1f;
                    var speed = CurrentSize * KeyPanSpeed * mult * dt;
                    GroundAxes(Yaw, out var right, out var forward);
                    TargetCenter = ClampTarget(TargetCenter + right * (dir.x * speed) + forward * (dir.y * speed), layout);
                }

                var rotDir = (Input.GetKey(KeyCode.Q) ? 1f : 0f) - (Input.GetKey(KeyCode.E) ? 1f : 0f);
                if (rotDir != 0f)
                {
                    _keyRotHeld += dt;
                    if (_keyRotHeld >= KeyRotHoldDelay) TargetYaw += rotDir * KeyRotSpeed * dt;
                }
                else
                {
                    _keyRotHeld = 0f;
                }
            }
            else
            {
                _keyRotHeld = 0f;
            }

            var dirty = false;
            var panW = 1f - Mathf.Exp(-PanSmooth * dt);
            var rotW = 1f - Mathf.Exp(-RotSmooth * dt);
            var zoomW = 1f - Mathf.Exp(-ZoomSmooth * dt);

            if ((Center - TargetCenter).sqrMagnitude > 0.000004f)
            {
                Center = Vector3.Lerp(Center, TargetCenter, panW);
                dirty = true;
            }
            else if (Center != TargetCenter)
            {
                Center = TargetCenter;
                dirty = true;
            }

            if (Mathf.Abs(Yaw - TargetYaw) > 0.0001f)
            {
                Yaw = Mathf.Lerp(Yaw, TargetYaw, rotW);
                dirty = true;
            }
            else if (Yaw != TargetYaw)
            {
                Yaw = TargetYaw;
                dirty = true;
            }

            if (Mathf.Abs(Pitch - TargetPitch) > 0.0001f)
            {
                Pitch = Mathf.Lerp(Pitch, TargetPitch, rotW);
                dirty = true;
            }
            else if (Pitch != TargetPitch)
            {
                Pitch = TargetPitch;
                dirty = true;
            }

            if (Mathf.Abs(CurrentSize - TargetSize) > 0.0005f)
            {
                CurrentSize = Mathf.Lerp(CurrentSize, TargetSize, zoomW);
                dirty = true;
            }
            else if (CurrentSize != TargetSize)
            {
                CurrentSize = TargetSize;
                dirty = true;
            }

            if (dirty) Apply(iso);
        }

        public void ZoomStepBy(Camera iso, float delta, Dictionary<string, object> layout = null)
        {
            if (iso == null) return;
            ApplyZoom(iso, delta, layout, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            CurrentSize = TargetSize;
            Apply(iso);
        }

        public bool Handle(Camera iso, Dictionary<string, object> layout = null)
        {
            if (iso == null || !iso.enabled)
            {
                Dragging = false;
                RightDown = false;
                RightDragged = false;
                _hasLastMousePos = false;
                return false;
            }

            var handled = false;
            var overUi = IsPointerOverUi();
            if (!IsTextInputFocused())
            {
                if (Input.GetKeyDown(KeyCode.Q)) { RotateView(iso, KeyRotTap); handled = true; }
                if (Input.GetKeyDown(KeyCode.E)) { RotateView(iso, -KeyRotTap); handled = true; }
                if (Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.C)) { ResetHome(iso, false); handled = true; }
                if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus))
                {
                    ApplyZoom(iso, -1f, layout);
                    handled = true;
                }
                if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus))
                {
                    ApplyZoom(iso, 1f, layout);
                    handled = true;
                }
            }

            var mousePos = (Vector2)Input.mousePosition;
            var mouseDelta = _hasLastMousePos ? (mousePos - _lastMousePos) : Vector2.zero;
            _lastMousePos = mousePos;
            _hasLastMousePos = true;

            if (!overUi && Input.GetMouseButtonDown(2))
            {
                Dragging = true;
                mouseDelta = Vector2.zero;
                handled = true;
            }

            if (!overUi && Input.GetMouseButtonDown(1))
            {
                RightDown = true;
                RightDragged = false;
                RightStart = mousePos;
                mouseDelta = Vector2.zero;
                handled = true;
            }

            if (!overUi)
            {
                var scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) <= 0.0001f)
                {
                    try { scroll = Input.GetAxis("Mouse ScrollWheel") * 10f; }
                    catch { scroll = 0f; }
                }
                if (Mathf.Abs(scroll) > 0.0001f)
                {
                    var dir = -Mathf.Clamp(scroll * 1.5f, -3f, 3f);
                    var hasCursor = mousePos != Vector2.zero
                        && mousePos.x >= 0f && mousePos.y >= 0f
                        && mousePos.x <= Screen.width && mousePos.y <= Screen.height;
                    ApplyZoom(iso, dir, layout, hasCursor ? mousePos : (Vector2?)null);
                    handled = true;
                }
            }

            if (Dragging)
            {
                if (!Input.GetMouseButton(2) && !Input.GetMouseButtonUp(2))
                {
                    Dragging = false;
                }
                else if (mouseDelta.sqrMagnitude > 0.001f)
                {
                    var shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    if (shift)
                    {
                        var vpH = Mathf.Max(Screen.height, 1f);
                        var scalePerPixel = CurrentSize / vpH;
                        var pitchComp = Mathf.Max(Mathf.Sin(Pitch), 0.25f);
                        PanView(iso, -mouseDelta.x * scalePerPixel, (-mouseDelta.y * scalePerPixel) / pitchComp, layout);
                    }
                    else
                    {
                        RotateView(iso, -mouseDelta.x * OrbitYawSens, -mouseDelta.y * OrbitPitchSens);
                    }
                    handled = true;
                }
            }

            if (RightDown)
            {
                if (!Input.GetMouseButton(1) && !Input.GetMouseButtonUp(1))
                {
                    RightDown = false;
                    RightDragged = false;
                }
                else
                {
                    if (!RightDragged && Vector2.Distance(mousePos, RightStart) > RightDragThreshold)
                        RightDragged = true;
                    if (RightDragged && mouseDelta.sqrMagnitude > 0.001f)
                    {
                        var vpH = Mathf.Max(Screen.height, 1f);
                        var scalePerPixel = CurrentSize / vpH;
                        var pitchComp = Mathf.Max(Mathf.Sin(Pitch), 0.25f);
                        PanView(iso, -mouseDelta.x * scalePerPixel, (-mouseDelta.y * scalePerPixel) / pitchComp, layout);
                        handled = true;
                    }
                }
            }

            if (Input.GetMouseButtonUp(2))
            {
                var wasDragging = Dragging;
                Dragging = false;
                if (wasDragging) handled = true;
            }

            if (Input.GetMouseButtonUp(1))
            {
                var wasDragged = RightDragged;
                RightDown = false;
                RightDragged = false;
                if (wasDragged) handled = true;
            }

            return handled;
        }

        public void EnterPov(Camera pov, Vector3 floorPos, float yawRad = 0f, float pitchRad = PovDefaultPitch)
        {
            if (pov == null) return;
            pov.orthographic = false;
            ApplyPovFov(pov);
            EnsureClipPlanes(pov);
            PovYaw = yawRad;
            PovPitch = Mathf.Clamp(pitchRad, PovMinPitch, PovMaxPitch);
            PovBobPhase = 0f;
            PovVOffset = 0f;
            PovLookDragging = false;
            _hasLastMousePos = false;
            pov.transform.position = new Vector3(floorPos.x, PovEyeHeight, floorPos.z);
            pov.transform.localEulerAngles = new Vector3(-PovPitch * Mathf.Rad2Deg, PovYaw * Mathf.Rad2Deg, 0f);
        }

        public Vector3 ExitPov(Camera pov)
        {
            PovLookDragging = false;
            PovBobPhase = 0f;
            PovVOffset = 0f;
            _hasLastMousePos = false;
            if (pov == null) return Center;
            return new Vector3(pov.transform.position.x, 0f, pov.transform.position.z);
        }

        public static void ApplyPovFov(Camera pov)
        {
            if (pov == null) return;
            pov.fieldOfView = Mathf.Clamp(DisplayPrefs.Fov, 50, 110);
        }

        public bool MovePov(Camera pov, Vector3 proposed, Dictionary<string, object> layout = null, bool annexVisible = false)
        {
            if (pov == null) return false;
            var d = layout ?? new Dictionary<string, object>();
            var before = pov.transform.position;
            var baseY = PovEyeHeight + PovVOffset;
            proposed.y = baseY;
            var sysBefore = new System.Numerics.Vector3(before.x, 0f, before.z);
            var sysProp = new System.Numerics.Vector3(proposed.x, 0f, proposed.z);
            if (StudioNavigation.Open(d, sysBefore, sysProp, annexVisible))
            {
                pov.transform.position = proposed;
                return true;
            }
            var slideX = new Vector3(proposed.x, baseY, before.z);
            if (StudioNavigation.Open(d, sysBefore, new System.Numerics.Vector3(slideX.x, 0f, slideX.z), annexVisible))
            {
                pov.transform.position = slideX;
                return true;
            }
            var slideZ = new Vector3(before.x, baseY, proposed.z);
            if (StudioNavigation.Open(d, sysBefore, new System.Numerics.Vector3(slideZ.x, 0f, slideZ.z), annexVisible))
            {
                pov.transform.position = slideZ;
                return true;
            }
            return false;
        }

        public void TickPov(Camera pov, float delta, Dictionary<string, object> layout = null, bool annexVisible = false, bool allowMouseLook = true)
        {
            if (pov == null || !pov.enabled) return;
            ApplyPovFov(pov);
            EnsureClipPlanes(pov);
            var dt = Mathf.Clamp(delta, 0f, 0.1f);
            var typing = IsTextInputFocused();
            var overUi = IsPointerOverUi();

            var mousePos = (Vector2)Input.mousePosition;
            var mouseDelta = _hasLastMousePos ? (mousePos - _lastMousePos) : Vector2.zero;
            _lastMousePos = mousePos;
            _hasLastMousePos = true;

            if (allowMouseLook)
            {
                if (!overUi && (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)))
                {
                    PovLookDragging = true;
                    mouseDelta = Vector2.zero;
                }
                if (PovLookDragging && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
                    PovLookDragging = false;
                if (PovLookDragging && mouseDelta.sqrMagnitude > 0.001f)
                {
                    PovYaw += mouseDelta.x * PovMouseYawSens;
                    PovPitch = Mathf.Clamp(PovPitch + mouseDelta.y * PovMousePitchSens, PovMinPitch, PovMaxPitch);
                }
                if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
                    PovLookDragging = false;
            }

            if (!typing)
            {
                var yawDir = (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                var pitchDir = (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                PovYaw += yawDir * PovKeyTurnSpeed * dt;
                PovPitch = Mathf.Clamp(PovPitch + pitchDir * PovKeyTurnSpeed * dt, PovMinPitch, PovMaxPitch);
            }

            pov.transform.localEulerAngles = new Vector3(-PovPitch * Mathf.Rad2Deg, PovYaw * Mathf.Rad2Deg, 0f);

            var before = pov.transform.position;
            if (!typing)
            {
                var move = Vector3.zero;
                if (Input.GetKey(KeyCode.W)) move += pov.transform.forward;
                if (Input.GetKey(KeyCode.S)) move -= pov.transform.forward;
                if (Input.GetKey(KeyCode.D)) move += pov.transform.right;
                if (Input.GetKey(KeyCode.A)) move -= pov.transform.right;
                move.y = 0f;
                if (move.sqrMagnitude > 0.000001f)
                {
                    move.Normalize();
                    MovePov(pov, before + move * (dt * PovMoveSpeed), layout, annexVisible);
                }
            }

            var after = pov.transform.position;
            var stride = new Vector2(after.x - before.x, after.z - before.z).magnitude;
            if (DisplayPrefs.CameraBob)
            {
                if (stride > 0.00001f)
                {
                    PovBobPhase = (PovBobPhase + stride * PovBobFreq) % (Mathf.PI * 2f);
                    PovVOffset = Mathf.Sin(PovBobPhase) * PovBobAmp;
                }
                else
                {
                    PovVOffset = Mathf.MoveTowards(PovVOffset, 0f, dt * PovBobReturnSpeed);
                }
            }
            else
            {
                PovVOffset = 0f;
            }
            pov.transform.position = new Vector3(after.x, PovEyeHeight + PovVOffset, after.z);
        }
    }
}
