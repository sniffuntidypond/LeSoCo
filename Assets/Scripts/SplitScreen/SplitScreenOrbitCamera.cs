using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using LeSoCo.UI;

namespace LeSoCo.SplitScreen
{
    public enum CameraViewPreset
    {
        Perspective, // Default 3/4 athletic observation view (Yaw: 15°, Pitch: 10°)
        Front,       // Direct coronal front view (Yaw: 0°, Pitch: 0°)
        Back,        // Posterior back view (Yaw: 180°, Pitch: 0°)
        Left,        // Left sagittal side view (Yaw: -90°, Pitch: 0°)
        Right,       // Right sagittal side view (Yaw: 90°, Pitch: 0°)
        Top          // Overhead transverse view (Yaw: 0°, Pitch: 80°)
    }

    /// <summary>
    /// Orbit, Pan, and Zoom camera controller tailored for split-screen dual viewports.
    /// Supports free mouse orbiting (Left/Right drag), smooth panning (Middle/Shift drag or WASD),
    /// precision scroll zoom, double-click joint focusing, preset view angles (Front, Side, Back, Top),
    /// dynamic avatar hips tracking, and synchronized dual-camera orbiting.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(1000)]
    public class SplitScreenOrbitCamera : MonoBehaviour
    {
        [Header("Target Tracking")]
        [Tooltip("Target transform to orbit around (e.g. avatar Hips or root). Automatically resolves active hips if available.")]
        public Transform target;
        public Vector3 focusOffset = new Vector3(0f, 0.85f, 0f);
        [Tooltip("Vertical screen margin above the head when framing the character from feet to head (in meters).")]
        public float topHeadMarginMeters = 0.25f;
        [Tooltip("Bottom viewport offset below ground level so the feet rest cleanly where the visible camera view ends above the bottom timeline deck (in meters).")]
        public float bottomFeetOffsetMeters = 0.35f;
        [Tooltip("When enabled, automatically calculates focusOffset.y and distance so the feet sit where the camera view ends and the top frames the user's height.")]
        public bool autoFrameFeetToHead = true;

        [Header("Split Screen Viewport Filter")]
        [Tooltip("Normalized screen space bounds (0 to 1) where this camera captures mouse input.")]
        public Rect viewportRect = new Rect(0f, 0f, 0.5f, 1f);

        [Header("Navigation Limits & Speeds")]
        public float distance = 2.0f;
        public float minDistance = 0.45f;
        public float maxDistance = 8.0f;
        public float rotationSpeed = 160f;
        public float panSpeed = 0.95f;
        public float zoomSpeed = 4.0f;
        public float damping = 14f;

        public float pitchMin = -75f;
        public float pitchMax = 82f;
        public float maxPanRadius = 4.0f;

        [Header("Synchronized Orbiting")]
        public bool syncWithLinkedCamera = false;
        public SplitScreenOrbitCamera linkedCamera;

        // Current internal state
        public float currentYaw = 15f;
        public float currentPitch = 0f;
        public float targetYaw = 15f;
        public float targetPitch = 0f;
        public float targetDistance = 2.0f;
        public Vector3 currentPanOffset = Vector3.zero;
        public Vector3 targetPanOffset = Vector3.zero;

        // Default home state
        public float defaultYaw = 15f;
        public float defaultPitch = 0f;
        public float defaultDistance = 2.0f;

        private Camera cam;
        private bool isDraggingOrbit = false;
        private bool isDraggingPan = false;
        private Vector2 lastMousePos;
        private bool hasValidLastMousePos = false;

        // Double-click focus state
        private bool leftPressStartedClean = false;
        private Vector2 leftDownScreenPos;
        private float lastCleanClickTime = -1f;
        private Vector2 lastCleanClickPos;
        private const float DoubleClickTimeThreshold = 0.32f;
        private const float CleanClickMaxDragPx = 6f;
        private const float DoubleClickMaxSeparationPx = 15f;
        private const float MaxMouseDeltaPixelsPerFrame = 180f;

        // Smooth flight transition (Sketchfab/preset easing)
        private bool isFlying = false;
        private float flightTime = 0f;
        private float currentFlightDuration = 0.65f;
        private float flightStartYaw;
        private float flightDeltaYaw;
        private float flightStartPitch;
        private float flightDeltaPitch;
        private float flightStartDistance;
        private float flightTargetDistance;
        private Vector3 flightStartPan;
        private Vector3 flightTargetPan;

        // Smoothed character center tracking
        private Vector3 smoothedTargetCenter;
        private bool hasSmoothedTargetCenter = false;

        public const int TraineeStudioLayer = 30;
        public const int CoachStudioLayer = 31;

        public bool IsFlying => isFlying;
        public bool IsTraineeSide => gameObject.name.IndexOf("Trainee", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     (transform.parent != null && transform.parent.name.IndexOf("Trainee", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                     transform.position.x < 0f ||
                                     viewportRect.x < 0.25f;

        /// <summary>
        /// Returns true when an .lsc motion clip has been imported for this camera's viewport side.
        /// When no motion is imported, the user cannot turn/pan/zoom the camera.
        /// </summary>
        public bool HasMotionImported()
        {
            var controller = CoachTraineeSplitScreenController.Instance ?? GetComponentInParent<CoachTraineeSplitScreenController>();
            if (controller != null)
            {
                if (IsTraineeSide)
                {
                    return (controller.traineeFrames != null && controller.traineeFrames.Count > 0) || controller.currentTraineeClip != null;
                }
                else
                {
                    return (controller.coachFrames != null && controller.coachFrames.Count > 0) || controller.currentCoachClip != null;
                }
            }

            // Fallback when no controller is bound: check if target avatar is active
            ResolveTargetIfMissing();
            return target != null && target.gameObject.activeInHierarchy;
        }

        public int GetViewportCullingMask()
        {
            int oppositeLayer = IsTraineeSide ? CoachStudioLayer : TraineeStudioLayer;
            return ~(1 << oppositeLayer);
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();

            // Auto-heal empty or uninitialized viewportRect (width or height <= 0)
            if (viewportRect.width < 0.05f || viewportRect.height < 0.05f)
            {
                bool isCoach = gameObject.name.IndexOf("Coach", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               (transform.parent != null && transform.parent.name.IndexOf("Coach", StringComparison.OrdinalIgnoreCase) >= 0) ||
                               transform.position.x > 0f;
                viewportRect = isCoach ? new Rect(0.5f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 0.5f, 1f);
            }

            if (cam != null)
            {
                cam.rect = viewportRect;
                cam.cullingMask = GetViewportCullingMask();
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 500f;
            }

            Vector3 angles = transform.eulerAngles;
            currentYaw = targetYaw = defaultYaw = angles.y;
            currentPitch = targetPitch = defaultPitch = angles.x;
            if (currentPitch > 180f) currentPitch -= 360f;
            currentPitch = Mathf.Clamp(currentPitch, pitchMin, pitchMax);
            targetPitch = currentPitch;

            // Default pitch to 0 (horizontal eye-level framing) so feet align cleanly with the bottom of the camera view
            if (autoFrameFeetToHead)
            {
                defaultPitch = 0f;
                currentPitch = targetPitch = 0f;
            }

            targetDistance = defaultDistance = distance;
            ResolveTargetIfMissing();
            ApplyHeightFraming(GetConfiguredHeightMeters(), updateCurrentDistance: true);
        }

        private void Start()
        {
            ResolveTargetIfMissing();
            ApplyHeightFraming(GetConfiguredHeightMeters(), updateCurrentDistance: true);
            Vector3 center = GetRawTargetCenter();
            smoothedTargetCenter = center;
            hasSmoothedTargetCenter = true;
        }

        /// <summary>
        /// Retrieves the configured physical height of the athlete (in meters) for this viewport side.
        /// </summary>
        public float GetConfiguredHeightMeters()
        {
            var controller = CoachTraineeSplitScreenController.Instance;
            if (controller != null)
            {
                float cm = IsTraineeSide ? controller.traineeHeightCm : controller.coachHeightCm;
                if (cm >= 100f && cm <= 250f)
                {
                    return cm / 100f;
                }
            }

            ResolveTargetIfMissing();
            if (target != null && target.localScale.y > 0.1f)
            {
                return 1.75f * target.localScale.y;
            }

            return IsTraineeSide ? 1.75f : 1.80f;
        }

        /// <summary>
        /// Calculates the exact vertical pivot height (focusOffset.y) and camera distance so that
        /// the feet sit right where the visible camera view ends at the bottom (above the 96px timeline deck)
        /// and the top frames the user's height.
        /// </summary>
        public void CalculateFramingForHeight(float heightMeters, out float outFocusY, out float outDistance)
        {
            float clampedHeight = Mathf.Clamp(heightMeters, 1.0f, 2.5f);
            float effectiveBottomOffset = Mathf.Max(0.35f, bottomFeetOffsetMeters);
            float bottomY = -effectiveBottomOffset;
            float topY = clampedHeight + Mathf.Max(0.20f, topHeadMarginMeters);

            outFocusY = (bottomY + topY) * 0.5f;
            float halfVerticalSpan = (topY - bottomY) * 0.5f;

            float fovDeg = (cam != null && cam.fieldOfView > 10f) ? cam.fieldOfView : 60f;
            float tanHalfFov = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
            if (tanHalfFov < 0.01f) tanHalfFov = 0.57735f; // tan(30 deg)

            outDistance = Mathf.Clamp(halfVerticalSpan / tanHalfFov, minDistance, maxDistance);
        }

        /// <summary>
        /// Updates focusOffset and defaultDistance to frame the character from feet (where the camera view ends) to head height.
        /// </summary>
        public void ApplyHeightFraming(float heightMeters, bool updateCurrentDistance = true)
        {
            if (!autoFrameFeetToHead) return;

            CalculateFramingForHeight(heightMeters, out float focusY, out float framedDist);
            focusOffset = new Vector3(0f, focusY, 0f);
            defaultDistance = framedDist;
            defaultPitch = 0f;

            if (updateCurrentDistance && !isFlying)
            {
                targetDistance = distance = framedDist;
                targetPanOffset = currentPanOffset = Vector3.zero;
                targetPitch = currentPitch = defaultPitch;
                UpdateCameraTransformImmediate();
            }
        }

        /// <summary>
        /// Immediately updates the camera transform position and rotation to match the current orbit/framing state.
        /// </summary>
        public void UpdateCameraTransformImmediate()
        {
            Vector3 rawCenter = GetRawTargetCenter();
            smoothedTargetCenter = rawCenter;
            hasSmoothedTargetCenter = true;

            Vector3 pivot = smoothedTargetCenter + focusOffset + currentPanOffset;
            Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            float effectiveDist = CalculateFootAwareFramingDistance(pivot, rotation, distance);
            Vector3 position = pivot - (rotation * Vector3.forward * effectiveDist);

            transform.rotation = rotation;
            transform.position = position;
        }

        /// <summary>
        /// Ensures that when auto-framing from feet to head, the athlete's lowest/closest foot sole in 3D space
        /// never dips below the bottom edge of the visible camera view (above the 96px bottom timeline deck) during a stride or kick.
        /// </summary>
        public float CalculateFootAwareFramingDistance(Vector3 pivot, Quaternion rotation, float baseDistance)
        {
            if (!autoFrameFeetToHead) return baseDistance;
            if (currentPanOffset.sqrMagnitude > 0.002f || Mathf.Abs(currentPitch) > 5f) return baseDistance;
            if (Mathf.Abs(targetDistance - defaultDistance) > 0.08f) return baseDistance;

            ResolveTargetIfMissing();
            if (target == null || !target.gameObject.activeInHierarchy) return baseDistance;

            Animator anim = target.GetComponent<Animator>() ?? target.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) return baseDistance;

            Transform leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform leftToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
            Transform rightToes = anim.GetBoneTransform(HumanBodyBones.RightToes);

            if (leftFoot == null && rightFoot == null && leftToes == null && rightToes == null)
            {
                return baseDistance;
            }

            float scaleY = Mathf.Max(0.1f, target.lossyScale.y);
            float footSoleOffset = 0.085f * scaleY;
            float toeSoleOffset = 0.035f * scaleY;

            var controller = CoachTraineeSplitScreenController.Instance;
            bool isUiHidden = controller != null && controller.isUIHidden;
            // Visible camera view ends above the 96px bottom timeline deck + 3px selection frame border (viewport.y ≈ 0.092),
            // with a clean clearance so the bottom of the shoe sole rests right where the camera view ends (~0.115).
            float minFootViewportY = isUiHidden ? 0.035f : 0.115f;
            float bottomSpanFactor = Mathf.Max(0.1f, 0.5f - minFootViewportY);

            float fovDeg = (cam != null && cam.fieldOfView > 10f) ? cam.fieldOfView : 60f;
            float tanHalfFov = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
            if (tanHalfFov < 0.01f) tanHalfFov = 0.57735f;

            Vector3 camForward = rotation * Vector3.forward;
            Vector3 camUp = rotation * Vector3.up;

            float requiredDist = baseDistance;

            void CheckBoneSole(Transform bone, float soleOffset)
            {
                if (bone == null) return;
                Vector3 solePos = bone.position - Vector3.up * soleOffset;
                Vector3 rel = solePos - pivot;
                float dz = Vector3.Dot(rel, camForward);
                float dy = Vector3.Dot(rel, camUp);
                if (dy < -0.05f)
                {
                    float reqDepth = (-dy) / (2f * bottomSpanFactor * tanHalfFov);
                    float reqCamDist = reqDepth - dz;
                    if (reqCamDist > requiredDist)
                    {
                        requiredDist = reqCamDist;
                    }
                }
            }

            CheckBoneSole(leftFoot, footSoleOffset);
            CheckBoneSole(rightFoot, footSoleOffset);
            CheckBoneSole(leftToes, toeSoleOffset);
            CheckBoneSole(rightToes, toeSoleOffset);

            return Mathf.Clamp(requiredDist, minDistance, maxDistance);
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            hasSmoothedTargetCenter = false;
        }

        public void ResetView()
        {
            SetPresetView(CameraViewPreset.Perspective, smooth: true);
        }

        public void CopyAnglesFrom(float yaw, float pitch)
        {
            if (!HasMotionImported()) return;
            CancelFlight();
            targetYaw = yaw;
            targetPitch = Mathf.Clamp(pitch, pitchMin, pitchMax);
        }

        /// <summary>
        /// Smoothly or instantly transitions the camera to an athletic viewing preset
        /// (Front, Back, Left Side, Right Side, Top, or 3/4 Perspective).
        /// </summary>
        public void SetPresetView(CameraViewPreset preset, bool smooth = true)
        {
            if (smooth && !HasMotionImported()) return;

            if (autoFrameFeetToHead)
            {
                ApplyHeightFraming(GetConfiguredHeightMeters(), updateCurrentDistance: false);
            }

            float destYaw = defaultYaw;
            float destPitch = defaultPitch;
            float destDist = defaultDistance;
            Vector3 destPan = Vector3.zero;

            switch (preset)
            {
                case CameraViewPreset.Front:
                    destYaw = 0f;
                    destPitch = 0f;
                    destDist = defaultDistance;
                    break;
                case CameraViewPreset.Back:
                    destYaw = 180f;
                    destPitch = 0f;
                    destDist = defaultDistance;
                    break;
                case CameraViewPreset.Left:
                    destYaw = -90f;
                    destPitch = 0f;
                    destDist = defaultDistance;
                    break;
                case CameraViewPreset.Right:
                    destYaw = 90f;
                    destPitch = 0f;
                    destDist = defaultDistance;
                    break;
                case CameraViewPreset.Top:
                    destYaw = 0f;
                    destPitch = 80f;
                    destDist = defaultDistance * 1.15f;
                    break;
                case CameraViewPreset.Perspective:
                default:
                    destYaw = defaultYaw;
                    destPitch = defaultPitch;
                    destDist = defaultDistance;
                    break;
            }

            if (smooth)
            {
                StartFlight(destPan, destDist, destYaw, destPitch, 0.65f);
            }
            else
            {
                CancelFlight();
                targetPanOffset = currentPanOffset = destPan;
                targetDistance = distance = destDist;
                targetYaw = currentYaw = destYaw;
                targetPitch = currentPitch = destPitch;
            }

            if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
            {
                linkedCamera.SetPresetView(preset, smooth);
            }
        }

        /// <summary>
        /// Centers the camera on the character from feet (bottom of camera view) to head height.
        /// </summary>
        public void FrameCharacter(bool smooth = true)
        {
            if (smooth && !HasMotionImported()) return;

            if (autoFrameFeetToHead)
            {
                ApplyHeightFraming(GetConfiguredHeightMeters(), updateCurrentDistance: false);
            }

            float destPitch = autoFrameFeetToHead ? 0f : Mathf.Clamp(currentPitch, -20f, 40f);
            if (smooth)
            {
                StartFlight(Vector3.zero, defaultDistance, currentYaw, destPitch, 0.65f);
            }
            else
            {
                CancelFlight();
                targetPanOffset = currentPanOffset = Vector3.zero;
                targetDistance = distance = defaultDistance;
                targetPitch = currentPitch = destPitch;
            }

            if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
            {
                linkedCamera.FrameCharacter(smooth);
            }
        }

        /// <summary>
        /// Incremental orbit rotation triggered by UI buttons or keyboard shortcuts.
        /// </summary>
        public void OrbitCamera(float deltaYaw, float deltaPitch)
        {
            if (!HasMotionImported()) return;
            CancelFlight();
            targetYaw += deltaYaw;
            targetPitch = Mathf.Clamp(targetPitch + deltaPitch, pitchMin, pitchMax);

            if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
            {
                linkedCamera.CopyAnglesFrom(targetYaw, targetPitch);
            }
        }

        /// <summary>
        /// Incremental camera pan triggered by UI buttons or keyboard shortcuts.
        /// </summary>
        public void PanCamera(float deltaX, float deltaY)
        {
            if (!HasMotionImported()) return;
            CancelFlight();
            Quaternion camRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 right = camRot * Vector3.right;
            Vector3 up = camRot * Vector3.up;
            float step = (targetDistance * 0.08f) * panSpeed;
            targetPanOffset += (right * deltaX + up * deltaY) * step;
            targetPanOffset = ClampPanOffset(targetPanOffset);

            if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
            {
                linkedCamera.targetPanOffset = targetPanOffset;
            }
        }

        /// <summary>
        /// Incremental zoom in/out triggered by UI buttons or keyboard shortcuts.
        /// </summary>
        public void ZoomCamera(float deltaZoom)
        {
            if (!HasMotionImported()) return;
            CancelFlight();
            targetDistance = Mathf.Clamp(targetDistance + deltaZoom, minDistance, maxDistance);

            if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
            {
                linkedCamera.targetDistance = targetDistance;
            }
        }

        public void CancelFlight()
        {
            if (!isFlying) return;
            isFlying = false;
            targetYaw = currentYaw;
            targetPitch = currentPitch;
            targetDistance = distance;
            targetPanOffset = currentPanOffset;
        }

        public void StartFlight(Vector3 destPan, float destDist, float destYaw, float destPitch, float duration)
        {
            isFlying = true;
            flightTime = 0f;
            currentFlightDuration = Mathf.Max(duration, 0.2f);

            flightStartPan = currentPanOffset;
            flightTargetPan = ClampPanOffset(destPan);

            flightStartDistance = distance;
            flightTargetDistance = Mathf.Clamp(destDist, minDistance, maxDistance);

            flightStartYaw = currentYaw;
            flightDeltaYaw = Mathf.DeltaAngle(currentYaw, destYaw);

            flightStartPitch = currentPitch;
            float clampedDestPitch = Mathf.Clamp(destPitch, pitchMin, pitchMax);
            flightDeltaPitch = clampedDestPitch - currentPitch;

            targetYaw = currentYaw;
            targetPitch = currentPitch;
            targetDistance = distance;
            targetPanOffset = currentPanOffset;
        }

        public bool IsMouseInsideViewport()
        {
            Vector2 mouse = Input.mousePosition;
            float screenW = Mathf.Max(1f, Screen.width);
            float screenH = Mathf.Max(1f, Screen.height);
            float normX = mouse.x / screenW;
            float normY = mouse.y / screenH;

            // Ignore if in top navbar (~44px) or bottom timeline deck (~95px)
            // (Only filter top/bottom margins when UI is visible)
            var controller = CoachTraineeSplitScreenController.Instance;
            bool isUiHidden = controller != null && controller.isUIHidden;

            if (!isUiHidden)
            {
                float topMarginNorm = 44f / screenH;
                float bottomMarginNorm = CoachTraineeSplitScreenController.BottomTimelineDeckHeight / screenH;
                if (normY < bottomMarginNorm || normY > (1f - topMarginNorm))
                {
                    return false;
                }
            }

            return viewportRect.Contains(new Vector2(normX, normY));
        }

        /// <summary>
        /// Returns true ONLY if the mouse is hovering over an actual interactive control (Button, Slider, Toggle, InputField),
        /// ensuring decorative panels, hints, and placeholder text prompts NEVER block camera dragging!
        /// </summary>
        public static bool IsPointerOverInteractiveUI()
        {
            if (EventSystem.current == null) return false;
            if (!EventSystem.current.IsPointerOverGameObject()) return false;

            var ped = new PointerEventData(EventSystem.current)
            {
                position = Input.mousePosition
            };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, results);

            for (int i = 0; i < results.Count; i++)
            {
                var go = results[i].gameObject;
                if (go == null) continue;

                // Interactive controls block camera dragging
                if (go.GetComponentInParent<UnityEngine.UI.Selectable>() != null) return true;
                if (go.GetComponentInParent<UnityEngine.UI.ScrollRect>() != null) return true;
                if (go.GetComponentInParent<TMP_InputField>() != null) return true;

                // Modal dialogs and tutorial cards block camera dragging
                string goName = go.name;
                if (goName.Contains("TutorialCard") || goName.Contains("Modal") || goName.Contains("QuitPrompt"))
                {
                    return true;
                }
            }

            return false;
        }

        private void Update()
        {
            HandleMouseInput();
            HandleKeyboardNavigation();
        }

        private void HandleMouseInput()
        {
            Vector2 currentMouse = Input.mousePosition;

            if (!hasValidLastMousePos)
            {
                lastMousePos = currentMouse;
                hasValidLastMousePos = true;
            }

            if (!HasMotionImported())
            {
                isDraggingOrbit = false;
                isDraggingPan = false;
                leftPressStartedClean = false;
                lastMousePos = currentMouse;
                return;
            }

            bool inBounds = IsMouseInsideViewport();
            bool overInteractiveUI = IsPointerOverInteractiveUI();

            bool shiftOrAlt = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ||
                              Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            // 1. Mouse ScrollWheel Zoom (Zoom smoothly into the viewport)
            if (inBounds && !overInteractiveUI)
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    CancelFlight();
                    targetDistance = Mathf.Clamp(targetDistance - (scroll * zoomSpeed * targetDistance * 0.35f), minDistance, maxDistance);
                    if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
                    {
                        linkedCamera.targetDistance = targetDistance;
                    }
                }
            }

            // 2. Drag Start Detection
            if (inBounds && !overInteractiveUI)
            {
                // Middle click = Pan
                if (Input.GetMouseButtonDown(2))
                {
                    CancelFlight();
                    isDraggingPan = true;
                    isDraggingOrbit = false;
                    lastMousePos = currentMouse;
                }
                // Right click = Pan (with Shift/Alt) or Orbit
                else if (Input.GetMouseButtonDown(1))
                {
                    CancelFlight();
                    if (shiftOrAlt) isDraggingPan = true;
                    else isDraggingOrbit = true;
                    lastMousePos = currentMouse;
                }
                // Left click = Pan (with Shift/Alt) or Orbit
                else if (Input.GetMouseButtonDown(0))
                {
                    CancelFlight();
                    if (shiftOrAlt)
                    {
                        isDraggingPan = true;
                        isDraggingOrbit = false;
                    }
                    else
                    {
                        isDraggingOrbit = true;
                        isDraggingPan = false;
                    }
                    lastMousePos = currentMouse;
                    leftPressStartedClean = true;
                    leftDownScreenPos = currentMouse;
                }
            }

            // 3. Drag Release & Transition
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
            {
                isDraggingOrbit = false;
                isDraggingPan = false;
            }
            else if (isDraggingPan && Input.GetMouseButton(1) && !shiftOrAlt && !Input.GetMouseButton(2))
            {
                // Switched from right-pan to right-orbit seamlessly
                isDraggingPan = false;
                isDraggingOrbit = true;
            }

            // Double-Click joint / turf focusing
            if (Input.GetMouseButtonUp(0) && leftPressStartedClean)
            {
                leftPressStartedClean = false;
                if (!overInteractiveUI && Vector2.Distance(currentMouse, leftDownScreenPos) <= CleanClickMaxDragPx)
                {
                    float now = Time.unscaledTime;
                    if (lastCleanClickTime > 0f &&
                        (now - lastCleanClickTime) <= DoubleClickTimeThreshold &&
                        Vector2.Distance(currentMouse, lastCleanClickPos) <= DoubleClickMaxSeparationPx)
                    {
                        lastCleanClickTime = -1f;
                        OnDoubleClickFocus(currentMouse);
                    }
                    else
                    {
                        lastCleanClickTime = now;
                        lastCleanClickPos = currentMouse;
                    }
                }
            }

            // 4. Drag Delta Processing
            Vector2 mouseDelta = currentMouse - lastMousePos;
            lastMousePos = currentMouse;
            mouseDelta = Vector2.ClampMagnitude(mouseDelta, MaxMouseDeltaPixelsPerFrame);

            float screenH = Mathf.Max(360f, (float)Screen.height);

            if (isDraggingOrbit && mouseDelta.sqrMagnitude > 0.0001f)
            {
                CancelFlight();
                float degPerPixel = (rotationSpeed / 600f) * (1080f / screenH);
                targetYaw += mouseDelta.x * degPerPixel;
                targetPitch -= mouseDelta.y * degPerPixel;
                targetPitch = Mathf.Clamp(targetPitch, pitchMin, pitchMax);

                if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
                {
                    linkedCamera.CopyAnglesFrom(targetYaw, targetPitch);
                }
            }
            else if (isDraggingPan && mouseDelta.sqrMagnitude > 0.0001f)
            {
                CancelFlight();
                float fov = (cam != null && cam.fieldOfView > 1f) ? cam.fieldOfView : 60f;
                float worldPerPixel = (2f * Mathf.Max(minDistance, distance) * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) / screenH;

                Quaternion camRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
                Vector3 right = camRot * Vector3.right;
                Vector3 up = camRot * Vector3.up;

                Vector3 panMovement = (-right * mouseDelta.x - up * mouseDelta.y) * (worldPerPixel * panSpeed);
                targetPanOffset = ClampPanOffset(targetPanOffset + panMovement);

                if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
                {
                    linkedCamera.targetPanOffset = targetPanOffset;
                }
            }
        }

        private void HandleKeyboardNavigation()
        {
            if (ModernUITheme.IsAnyInputFieldFocused()) return;
            if (!HasMotionImported()) return;

            // Only respond if this camera's screen half is active or hovered
            bool mouseInView = IsMouseInsideViewport();
            bool isTargetSelected = false;
            var controller = CoachTraineeSplitScreenController.Instance;
            if (controller != null)
            {
                isTargetSelected = (IsTraineeSide && controller.lastClickedSide == CoachTraineeSplitScreenController.SplitScreenTargetSide.Trainee) ||
                                   (!IsTraineeSide && controller.lastClickedSide == CoachTraineeSplitScreenController.SplitScreenTargetSide.Coach);
            }

            if (!mouseInView && !isTargetSelected && !syncWithLinkedCamera)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            // WASD Pan Controls
            float keyH = 0f;
            float keyV = 0f;
            if (Input.GetKey(KeyCode.W)) keyV += 1f;
            if (Input.GetKey(KeyCode.S)) keyV -= 1f;
            if (Input.GetKey(KeyCode.A)) keyH -= 1f;
            if (Input.GetKey(KeyCode.D)) keyH += 1f;

            if (keyH != 0f || keyV != 0f)
            {
                CancelFlight();
                Quaternion viewRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
                Vector3 panMove = ((viewRot * Vector3.right) * keyH + (viewRot * Vector3.up) * keyV) * (panSpeed * 2.5f * dt);
                targetPanOffset = ClampPanOffset(targetPanOffset + panMove);

                if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
                {
                    linkedCamera.targetPanOffset = targetPanOffset;
                }
            }

            // Q / E Orbit Yaw rotation
            float keyOrbit = 0f;
            if (Input.GetKey(KeyCode.Q)) keyOrbit -= 1f;
            if (Input.GetKey(KeyCode.E)) keyOrbit += 1f;

            if (keyOrbit != 0f)
            {
                CancelFlight();
                targetYaw += keyOrbit * rotationSpeed * 0.85f * dt;
                if (syncWithLinkedCamera && linkedCamera != null && linkedCamera.HasMotionImported())
                {
                    linkedCamera.CopyAnglesFrom(targetYaw, targetPitch);
                }
            }

            // Z / C Zoom in / out
            if (Input.GetKey(KeyCode.Z)) ZoomCamera(-zoomSpeed * 0.75f * dt);
            if (Input.GetKey(KeyCode.C)) ZoomCamera(zoomSpeed * 0.75f * dt);

            // 'F' Key: Frame Character
            if (Input.GetKeyDown(KeyCode.F))
            {
                FrameCharacter(smooth: true);
            }

            // 'R' Key: Reset to Home Perspective
            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetView();
            }

            // Quick Preset Hotkeys (NumPad or Number keys)
            if (Input.GetKeyDown(KeyCode.Keypad1) || Input.GetKeyDown(KeyCode.Alpha1))
            {
                SetPresetView(CameraViewPreset.Front, smooth: true);
            }
            else if (Input.GetKeyDown(KeyCode.Keypad3) || Input.GetKeyDown(KeyCode.Alpha2))
            {
                SetPresetView(CameraViewPreset.Right, smooth: true);
            }
            else if (Input.GetKeyDown(KeyCode.Keypad7) || Input.GetKeyDown(KeyCode.Alpha3))
            {
                SetPresetView(CameraViewPreset.Top, smooth: true);
            }
            else if (Input.GetKeyDown(KeyCode.Keypad9) || Input.GetKeyDown(KeyCode.Alpha4))
            {
                SetPresetView(CameraViewPreset.Back, smooth: true);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha5))
            {
                SetPresetView(CameraViewPreset.Left, smooth: true);
            }
            else if (Input.GetKeyDown(KeyCode.Keypad5) || Input.GetKeyDown(KeyCode.Keypad0))
            {
                FrameCharacter(smooth: true);
            }
        }

        private void OnDoubleClickFocus(Vector2 mousePos)
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(mousePos);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f, GetViewportCullingMask()))
            {
                Vector3 center = GetRawTargetCenter();
                Vector3 destPan = hit.point - center;
                destPan.y = Mathf.Clamp(destPan.y, -1.0f, 1.2f);
                float destDist = Mathf.Clamp(targetDistance > 1.8f ? 1.5f : targetDistance, minDistance, maxDistance);
                StartFlight(destPan, destDist, currentYaw, currentPitch, 0.55f);
            }
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (isFlying)
            {
                flightTime += dt;
                float rawT = Mathf.Clamp01(flightTime / currentFlightDuration);

                // Hermite smoothstep ease-in-out
                float t = rawT * rawT * (3f - 2f * rawT);

                currentYaw = flightStartYaw + flightDeltaYaw * t;
                currentPitch = Mathf.Clamp(flightStartPitch + flightDeltaPitch * t, pitchMin, pitchMax);
                distance = Mathf.Lerp(flightStartDistance, flightTargetDistance, t);
                currentPanOffset = Vector3.Lerp(flightStartPan, flightTargetPan, t);
                currentPanOffset = ClampPanOffset(currentPanOffset);

                targetYaw = currentYaw;
                targetPitch = currentPitch;
                targetDistance = distance;
                targetPanOffset = currentPanOffset;

                if (rawT >= 1.0f)
                {
                    isFlying = false;
                }
            }
            else
            {
                float t = 1f - Mathf.Exp(-damping * dt);
                currentYaw = Mathf.Lerp(currentYaw, targetYaw, t);
                currentPitch = Mathf.Clamp(Mathf.Lerp(currentPitch, targetPitch, t), pitchMin, pitchMax);
                distance = Mathf.Lerp(distance, targetDistance, t);
                currentPanOffset = Vector3.Lerp(currentPanOffset, targetPanOffset, t);
                currentPanOffset = ClampPanOffset(currentPanOffset);
            }

            // Smooth character center tracking so frame scrubbing or mocap spikes glide smoothly
            Vector3 rawCenter = GetRawTargetCenter();
            if (!hasSmoothedTargetCenter || Vector3.Distance(smoothedTargetCenter, rawCenter) > 4.0f)
            {
                smoothedTargetCenter = rawCenter;
                hasSmoothedTargetCenter = true;
            }
            else
            {
                float centerT = 1f - Mathf.Exp(-20f * dt);
                smoothedTargetCenter = Vector3.Lerp(smoothedTargetCenter, rawCenter, centerT);
            }

            Vector3 pivot = smoothedTargetCenter + focusOffset + currentPanOffset;
            Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 position = pivot - (rotation * Vector3.forward * distance);

            transform.rotation = rotation;
            transform.position = position;
        }

        public Vector3 GetRawTargetCenter()
        {
            ResolveTargetIfMissing();

            float studioX = IsTraineeSide ? -20f : 20f;
            Vector3 studioOrigin = new Vector3(studioX, 0f, 0f);

            if (target != null && target.gameObject.activeInHierarchy)
            {
                Vector3 basePos = target.position;
                Animator anim = target.GetComponent<Animator>() ?? target.GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman)
                {
                    Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                    if (hips != null && hips.position.sqrMagnitude > 0.001f)
                    {
                        Vector3 hipPos = hips.position;
                        // Keep horizontal tracking within studio platform bounds and use floor basePos.y
                        // since focusOffset (0, 1.0, 0) already elevates the camera pivot to torso height.
                        float maxStudioDrift = 1.0f;
                        float trackedX = Mathf.Clamp(hipPos.x, basePos.x - maxStudioDrift, basePos.x + maxStudioDrift);
                        float trackedZ = Mathf.Clamp(hipPos.z, basePos.z - maxStudioDrift, basePos.z + maxStudioDrift);
                        return new Vector3(trackedX, basePos.y, trackedZ);
                    }
                }

                return basePos;
            }

            // Fallback safe studio center
            return studioOrigin;
        }

        public Vector3 ClampPanOffset(Vector3 offset)
        {
            offset.x = Mathf.Clamp(offset.x, -maxPanRadius, maxPanRadius);
            offset.y = Mathf.Clamp(offset.y, -1.2f, 1.8f);
            offset.z = Mathf.Clamp(offset.z, -maxPanRadius, maxPanRadius);
            return offset;
        }

        public void ResolveTargetIfMissing()
        {
            if (target != null) return;

            string avatarName = IsTraineeSide ? "Trainee_Avatar" : "Coach_Avatar";
            string studioName = IsTraineeSide ? "Trainee_Studio" : "Coach_Studio";

            var studio = GameObject.Find(studioName);
            if (studio != null)
            {
                var t = studio.transform.Find(avatarName);
                if (t != null)
                {
                    target = t;
                    return;
                }
            }

            var go = GameObject.Find(avatarName);
            if (go != null)
            {
                target = go.transform;
            }
        }
    }
}
