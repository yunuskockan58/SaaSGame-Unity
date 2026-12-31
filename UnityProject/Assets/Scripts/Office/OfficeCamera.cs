using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using SaaSGame.Core;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.Office
{
    /// <summary>
    /// Smooth isometric tycoon camera controller with exponential damping,
    /// zoom-to-cursor on y=0 plane, middle-drag orbit, right-drag pan, Q/E rotation,
    /// WASD/Arrow pan, and Home/C reset.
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

        public Vector3 Center = Vector3.zero;
        public Vector3 TargetCenter = Vector3.zero;
        public Vector3 Origin = Vector3.zero;

        public float Yaw = DefaultYaw;
        public float TargetYaw = DefaultYaw;
        public float Pitch = DefaultPitch;
        public float TargetPitch = DefaultPitch;
        public float OrbitDistance = DefaultDistance;

        public float CurrentSize = 13.5f;
        public float TargetSize = 13.5f;

        public float DefaultYawSaved = DefaultYaw;
        public float DefaultPitchSaved = DefaultPitch;
        public float DefaultSizeSaved = 13.5f;

        public bool Dragging;
        public bool RightDown;
        public bool RightDragged;
        public Vector2 RightStart = Vector2.zero;

        private float _keyRotHeld;
        private bool _initialized;
        private Vector3 _lastAppliedPos = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        private float _lastAppliedSize = -1f;
        private Vector2 _lastMousePos = Vector2.zero;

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

        private static void EnsureClipPlanes(Camera iso)
        {
            iso.nearClipPlane = CamNear;
            iso.farClipPlane = CamFar;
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
                if (float.IsFinite(hit.x) && Vector3.Distance(hit, TargetCenter) < Mathf.Max(CurrentSize * 3f, 48f))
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
                return false;
            }

            var handled = false;
            var overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (Input.GetKeyDown(KeyCode.Q)) { RotateView(iso, KeyRotTap); handled = true; }
            if (Input.GetKeyDown(KeyCode.E)) { RotateView(iso, -KeyRotTap); handled = true; }
            if (Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.C)) { ResetHome(iso, false); handled = true; }
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) { ApplyZoom(iso, -1f, layout); handled = true; }
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) { ApplyZoom(iso, 1f, layout); handled = true; }

            var mousePos = (Vector2)Input.mousePosition;
            var mouseDelta = mousePos - _lastMousePos;
            _lastMousePos = mousePos;

            if (!overUi && Input.GetMouseButtonDown(2)) { Dragging = true; handled = true; }
            if (Input.GetMouseButtonUp(2)) { Dragging = false; handled = true; }

            if (Input.GetMouseButtonDown(1))
            {
                RightDown = !overUi;
                RightDragged = false;
                RightStart = mousePos;
            }
            if (Input.GetMouseButtonUp(1))
            {
                var wasDragged = RightDragged;
                RightDown = false;
                RightDragged = false;
                if (wasDragged) handled = true;
            }

            if (!overUi)
            {
                var scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) <= 0.0001f)
                    scroll = Input.GetAxis("Mouse ScrollWheel") * 10f;
                if (Mathf.Abs(scroll) > 0.0001f)
                {
                    var dir = -Mathf.Clamp(scroll * 1.5f, -3f, 3f);
                    ApplyZoom(iso, dir, layout, mousePos);
                    handled = true;
                }
            }

            if (Dragging && mouseDelta.sqrMagnitude > 0.001f)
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

            if (RightDown)
            {
                if (!RightDragged && Vector2.Distance(mousePos, RightStart) > 6f) RightDragged = true;
                if (RightDragged && mouseDelta.sqrMagnitude > 0.001f)
                {
                    var vpH = Mathf.Max(Screen.height, 1f);
                    var scalePerPixel = CurrentSize / vpH;
                    var pitchComp = Mathf.Max(Mathf.Sin(Pitch), 0.25f);
                    PanView(iso, -mouseDelta.x * scalePerPixel, (-mouseDelta.y * scalePerPixel) / pitchComp, layout);
                    handled = true;
                }
            }

            return handled;
        }
    }
}
