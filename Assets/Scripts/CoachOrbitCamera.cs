using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using LeSoCo.UI;
using LeSoCo.Serialization;

/// <summary>
/// Free-form 3D Camera Controller that orbits strictly around the character model.
/// Supports Sketchfab-style smooth camera flow and zooming between annotation numbers,
/// 360° free rotation, panning across body parts, and double-click focusing.
/// Runs late in LateUpdate so all character/replay bone poses have settled for the frame.
/// </summary>
[DefaultExecutionOrder(1000)]
public class CoachOrbitCamera : MonoBehaviour
{
    [Header("Target Tracking")]
    [Tooltip("Reference Transform on the character (e.g. Hips). If null or inactive, automatically tracks the active character avatar.")]
    public Transform target;

    [Header("Orbit & Pan Settings")]
    public float distance = 2.4f;
    public float rotationSpeed = 160.0f;
    public float panSpeed = 0.85f;
    public float zoomSpeed = 4.0f;
    public float damping = 14.0f;

    [Header("Limits (Constrained to Character Model)")]
    public float yMinLimit = -80f; // Allows looking up from below feet
    public float yMaxLimit = 85f;  // Allows looking down from above head
    public float distanceMin = 0.35f; // Close examination of joints, notes, hands, shoes
    public float distanceMax = 5.5f; // Full body framing without zooming into void

    [Header("Sketchfab-Style Flow & Zoom")]
    [Tooltip("Default zoom distance when flowing to focus on an annotation number")]
    public float focusedZoomDistance = 1.25f;
    [Tooltip("Duration in seconds for the smooth camera flight between annotation numbers")]
    public float transitionDuration = 0.85f;

    private enum DragMode
    {
        None,
        LeftOrbit,
        RightOrbit,
        MiddlePan,
        RightModifierPan
    }

    private Camera cam;
    private ReplayManager cachedReplayManager;
    private AnnotationPlacementController cachedPlacementController;

    private float currentX = 0.0f;
    private float currentY = 0.0f;
    private float targetX = 0.0f;
    private float targetY = 0.0f;
    private float targetDistance = 2.4f;

    // Offset relative to the character model's center (e.g. hips)
    private Vector3 currentFocusOffset = Vector3.zero;
    private Vector3 targetFocusOffset = Vector3.zero;
    private Vector3 smoothedCharacterCenter = Vector3.up;
    private bool hasSmoothedCharacterCenter = false;
    private bool isInitialized = false;

    // Drag & Double-Click State
    private DragMode activeDragMode = DragMode.None;
    private Vector2 lastMouseScreenPos;
    private bool hasValidLastMousePos = false;
    private bool leftPressStartedClean = false;
    private Vector2 leftDownScreenPos;
    private float lastCleanClickTime = -1f;
    private Vector2 lastCleanClickPos;
    private const float DoubleClickTimeThreshold = 0.30f;
    private const float CleanClickMaxDragPx = 5f;
    private const float DoubleClickMaxSeparationPx = 12f;
    private const float MaxMouseDeltaPixelsPerFrame = 180f;

    // Smooth Flight State (Sketchfab transition)
    private bool isFlying = false;
    private float flightTime = 0f;
    private float currentFlightDuration = 0.85f;
    private Vector3 flightStartFocusOffset;
    private Vector3 flightTargetFocusOffset;
    private float flightStartDistance;
    private float flightTargetDistance;
    private float flightStartX;
    private float flightStartY;
    private float flightDeltaX;
    private float flightDeltaY;

    public bool IsFlying => isFlying;
    public Vector3 CurrentFocusOffset => currentFocusOffset;
    public float CurrentDistance => distance;
    public float CurrentYaw => currentX;
    public float CurrentPitch => currentY;

    private const float MaxCloseInspectionNearClip = 0.03f;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        EnsureCloseInspectionNearClip();

        // Ensure generous free-form limits
        if (yMinLimit > -70f) yMinLimit = -80f;
        if (yMaxLimit < 80f) yMaxLimit = 85f;
        if (distanceMin > 0.45f) distanceMin = 0.35f;
        if (distanceMax > 6.0f) distanceMax = 5.5f;
        if (panSpeed <= 0.01f) panSpeed = 0.85f;
        if (focusedZoomDistance <= 0.2f) focusedZoomDistance = 1.25f;
        if (transitionDuration <= 0.1f) transitionDuration = 0.85f;
    }

    /// <summary>
    /// Keeps the camera near clip plane tight enough for close-up joint/annotation inspection
    /// so annotation numbers and world note cards never clip out when zooming or orbiting close.
    /// </summary>
    private void EnsureCloseInspectionNearClip()
    {
        if (cam != null && cam.nearClipPlane > MaxCloseInspectionNearClip)
        {
            cam.nearClipPlane = MaxCloseInspectionNearClip;
        }
    }

    private void OnEnable()
    {
        activeDragMode = DragMode.None;
        hasValidLastMousePos = false;
        leftPressStartedClean = false;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        activeDragMode = DragMode.None;
        hasValidLastMousePos = false;
        leftPressStartedClean = false;
    }

    private void Start()
    {
        if (cam == null) cam = GetComponent<Camera>() ?? Camera.main;
        EnsureCloseInspectionNearClip();

        if (!isInitialized)
        {
            InitializeCamera();
        }
    }

    public void CaptureCameraState(out float yaw, out float pitch, out float dist, out Vector3 focusOffset)
    {
        if (!isInitialized)
        {
            InitializeCamera();
        }

        yaw = isFlying ? currentX : targetX;
        pitch = Mathf.Clamp(isFlying ? currentY : targetY, yMinLimit, yMaxLimit);
        dist = Mathf.Clamp(isFlying ? distance : targetDistance, distanceMin, distanceMax);
        focusOffset = ClampOffsetToCharacter(isFlying ? currentFocusOffset : targetFocusOffset);
    }

    public void RestoreCameraState(float yaw, float pitch, float dist, Vector3 focusOffset)
    {
        if (cam == null)
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
        }
        EnsureCloseInspectionNearClip();

        isFlying = false;
        currentX = yaw;
        targetX = yaw;

        currentY = Mathf.Clamp(pitch, yMinLimit, yMaxLimit);
        targetY = currentY;

        distance = Mathf.Clamp(dist, distanceMin, distanceMax);
        targetDistance = distance;

        currentFocusOffset = ClampOffsetToCharacter(focusOffset);
        targetFocusOffset = currentFocusOffset;

        Vector3 charCenter = GetCharacterCenter();
        smoothedCharacterCenter = charCenter;
        hasSmoothedCharacterCenter = true;

        Vector3 pivotPoint = smoothedCharacterCenter + currentFocusOffset;
        Quaternion rotation = Quaternion.Euler(currentY, currentX, 0f);
        transform.rotation = rotation;
        transform.position = rotation * new Vector3(0.0f, 0.0f, -distance) + pivotPoint;

        lastMouseScreenPos = Input.mousePosition;
        hasValidLastMousePos = true;
        isInitialized = true;
    }

    private void InitializeCamera()
    {
        Vector3 angles = transform.eulerAngles;
        currentX = angles.y;
        targetX = currentX;

        currentY = angles.x;
        if (currentY > 180f) currentY -= 360f;
        currentY = Mathf.Clamp(currentY, yMinLimit, yMaxLimit);
        targetY = currentY;

        Vector3 charCenter = GetCharacterCenter();
        smoothedCharacterCenter = charCenter;
        hasSmoothedCharacterCenter = true;

        // Project initial camera ray onto the character so Frame 1 matches the scene camera seamlessly with zero jump
        Quaternion initialRot = Quaternion.Euler(currentY, currentX, 0f);
        Vector3 initialForward = initialRot * Vector3.forward;
        float projectedDist = Vector3.Dot(charCenter - transform.position, initialForward);
        float distToChar = projectedDist > 0.05f ? projectedDist : Vector3.Distance(transform.position, charCenter);

        if (distToChar >= distanceMin && distToChar <= distanceMax)
        {
            targetDistance = distToChar;
            distance = distToChar;
        }
        else
        {
            targetDistance = Mathf.Clamp(distance, distanceMin, distanceMax);
            distance = targetDistance;
        }

        Vector3 naturalPivot = transform.position + initialForward * distance;
        currentFocusOffset = ClampOffsetToCharacter(naturalPivot - charCenter);
        targetFocusOffset = currentFocusOffset;

        lastMouseScreenPos = Input.mousePosition;
        hasValidLastMousePos = true;
        isInitialized = true;
    }

    private void LateUpdate()
    {
        if (!isInitialized)
        {
            InitializeCamera();
        }
        EnsureCloseInspectionNearClip();

        // 1. Process User Inputs (Orbit, Pan, Zoom, Double-Click Focus)
        HandleInputs();

        // 2. Smooth Damping or Flight Application around Character Model
        ApplyCameraTransform();
    }

    private void CancelFlightAtCurrentPose()
    {
        if (!isFlying) return;
        isFlying = false;
        targetX = currentX;
        targetY = currentY;
        targetDistance = distance;
        targetFocusOffset = currentFocusOffset;
    }

    private bool IsPointerOverBlockingUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private bool IsPointerOver3DMarkerPin()
    {
        if (cam == null) cam = GetComponent<Camera>() ?? Camera.main;
        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            if (col == null) continue;
            if (col.GetComponentInParent<Annotation3DMarker>() != null)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Handles orbit, pan, zoom, double-click focus, and keyboard navigation
    /// </summary>
    private void HandleInputs()
    {
        bool isPointerOverUI = IsPointerOverBlockingUI();

        // Check if drawing or note placement is active
        bool isDrawingActive = (AnnotationManager.Instance != null && AnnotationManager.Instance.IsAnyDrawingToolActive);
        if (cachedPlacementController == null)
        {
            cachedPlacementController = Object.FindFirstObjectByType<AnnotationPlacementController>();
        }
        bool isPlacingNote = cachedPlacementController != null && cachedPlacementController.isPlacing;

        Vector2 currentMousePos = Input.mousePosition;
        if (!hasValidLastMousePos)
        {
            lastMouseScreenPos = currentMousePos;
            hasValidLastMousePos = true;
        }

        bool shiftOrAlt = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ||
                          Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

        // --- 1. ZOOM (Scroll Wheel, only when pointer is over the 3D viewport) ---
        if (!isPointerOverUI)
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                CancelFlightAtCurrentPose();
                targetDistance = Mathf.Clamp(targetDistance - (scroll * zoomSpeed), distanceMin, distanceMax);
            }
        }

        // --- 2. LATCH DRAG OWNERSHIP ON BUTTON DOWN (prevents UI slider slips or mid-drag UI hover jumps) ---
        if (Input.GetMouseButtonDown(2) && !isPointerOverUI)
        {
            activeDragMode = DragMode.MiddlePan;
            lastMouseScreenPos = currentMousePos;
        }
        else if (Input.GetMouseButtonDown(1) && !isPointerOverUI)
        {
            activeDragMode = shiftOrAlt ? DragMode.RightModifierPan : DragMode.RightOrbit;
            lastMouseScreenPos = currentMousePos;
        }
        else if (Input.GetMouseButtonDown(0))
        {
            if (!isPointerOverUI && !isDrawingActive)
            {
                activeDragMode = DragMode.LeftOrbit;
                lastMouseScreenPos = currentMousePos;
                leftPressStartedClean = !isPlacingNote && !IsPointerOver3DMarkerPin();
                leftDownScreenPos = currentMousePos;
            }
            else
            {
                if (activeDragMode == DragMode.LeftOrbit) activeDragMode = DragMode.None;
                leftPressStartedClean = false;
            }
        }

        // Release or transition active drag mode cleanly
        if (activeDragMode == DragMode.MiddlePan && !Input.GetMouseButton(2))
        {
            activeDragMode = DragMode.None;
        }
        else if ((activeDragMode == DragMode.RightOrbit || activeDragMode == DragMode.RightModifierPan))
        {
            if (!Input.GetMouseButton(1))
            {
                activeDragMode = DragMode.None;
            }
            else
            {
                activeDragMode = shiftOrAlt ? DragMode.RightModifierPan : DragMode.RightOrbit;
            }
        }
        else if (activeDragMode == DragMode.LeftOrbit)
        {
            if (!Input.GetMouseButton(0) || isDrawingActive)
            {
                activeDragMode = DragMode.None;
            }
        }

        // Compute frame-rate-independent pixel delta (clamped against OS / focus cursor jumps)
        Vector2 pixelDelta = currentMousePos - lastMouseScreenPos;
        lastMouseScreenPos = currentMousePos;
        pixelDelta = Vector2.ClampMagnitude(pixelDelta, MaxMouseDeltaPixelsPerFrame);

        float screenHeight = Mathf.Max(360f, (float)Screen.height);

        // --- 3. APPLY ACTIVE PAN OR ORBIT ---
        if (activeDragMode == DragMode.MiddlePan || activeDragMode == DragMode.RightModifierPan)
        {
            if (pixelDelta.sqrMagnitude > 0.0001f)
            {
                CancelFlightAtCurrentPose();

                float fovDeg = (cam != null && cam.fieldOfView > 1f) ? cam.fieldOfView : 60f;
                float worldUnitsPerPixel = (2f * Mathf.Max(distanceMin, distance) * Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad)) / screenHeight;

                Quaternion viewRot = Quaternion.Euler(currentY, currentX, 0f);
                Vector3 camRight = viewRot * Vector3.right;
                Vector3 camUp = viewRot * Vector3.up;

                Vector3 panMovement = (-camRight * pixelDelta.x - camUp * pixelDelta.y) * (worldUnitsPerPixel * panSpeed);
                targetFocusOffset = ClampOffsetToCharacter(targetFocusOffset + panMovement);
            }
        }
        else if (activeDragMode == DragMode.RightOrbit || activeDragMode == DragMode.LeftOrbit)
        {
            bool allowOrbitDelta = activeDragMode == DragMode.RightOrbit ||
                !isPlacingNote ||
                Vector2.Distance(currentMousePos, leftDownScreenPos) > CleanClickMaxDragPx;
            if (allowOrbitDelta && pixelDelta.sqrMagnitude > 0.0001f)
            {
                CancelFlightAtCurrentPose();

                // Frame-rate-independent degrees per screen pixel (0.25 deg/px at rotationSpeed=150 on 1080p)
                float degPerPixel = (rotationSpeed / 600f) * (1080f / screenHeight);
                targetX += pixelDelta.x * degPerPixel;
                targetY -= pixelDelta.y * degPerPixel;
                targetY = Mathf.Clamp(targetY, yMinLimit, yMaxLimit);
            }
        }

        // --- 4. DOUBLE-CLICK TO FOCUS ON CHARACTER MODEL (only on genuine stationary clicks, never orbit drags) ---
        if (Input.GetMouseButtonUp(0) && leftPressStartedClean)
        {
            leftPressStartedClean = false;
            if (!isDrawingActive && !isPlacingNote && Vector2.Distance(currentMousePos, leftDownScreenPos) <= CleanClickMaxDragPx)
            {
                float now = Time.unscaledTime;
                if (lastCleanClickTime > 0f &&
                    (now - lastCleanClickTime) <= DoubleClickTimeThreshold &&
                    Vector2.Distance(currentMousePos, lastCleanClickPos) <= DoubleClickMaxSeparationPx)
                {
                    lastCleanClickTime = -1f;
                    if (cam == null) cam = Camera.main;
                    if (cam != null)
                    {
                        Ray ray = cam.ScreenPointToRay(currentMousePos);
                        if (CharacterHitboxHelper.RaycastCharacter(ray, out RaycastHit hit))
                        {
                            Vector3 center = GetCharacterCenter();
                            Vector3 destOffset = ClampOffsetToCharacter(hit.point - center);
                            float destDist = Mathf.Clamp(targetDistance > 1.6f ? 1.30f : targetDistance, distanceMin, distanceMax);
                            StartFlight(destOffset, destDist, currentX, currentY, 0.65f);
                        }
                    }
                }
                else
                {
                    lastCleanClickTime = now;
                    lastCleanClickPos = currentMousePos;
                }
            }
        }

        // --- 5. KEYBOARD PAN & FRAME SHORTCUT ---
        bool isTypingInField = LeSoCo.UI.ModernUITheme.IsAnyInputFieldFocused();

        if (!isTypingInField && !SaveReminderPrompt.IsOpen)
        {
            float keyH = 0f;
            float keyV = 0f;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) keyV += 1f;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) keyV -= 1f;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) keyH += 1f;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) keyH -= 1f;

            if (keyH != 0f || keyV != 0f)
            {
                CancelFlightAtCurrentPose();

                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                Quaternion viewRot = Quaternion.Euler(currentY, currentX, 0f);
                Vector3 keyMove = ((viewRot * Vector3.right) * keyH + (viewRot * Vector3.up) * keyV) * (panSpeed * 1.5f * dt);
                targetFocusOffset = ClampOffsetToCharacter(targetFocusOffset + keyMove);
            }

            // 'F' key: Frame the entire character model
            if (Input.GetKeyDown(KeyCode.F))
            {
                FrameCharacterModel();
            }
        }
    }

    /// <summary>
    /// Smoothly interpolates angles, distance, and focus position and applies orbit around the character model
    /// </summary>
    private void ApplyCameraTransform()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        if (isFlying)
        {
            flightTime += dt;
            float rawT = Mathf.Clamp01(flightTime / currentFlightDuration);

            // Sketchfab-style smooth ease-in-out (Hermite smoothstep)
            float t = rawT * rawT * (3f - 2f * rawT);

            currentX = flightStartX + flightDeltaX * t;
            currentY = Mathf.Clamp(flightStartY + flightDeltaY * t, yMinLimit, yMaxLimit);
            distance = Mathf.Lerp(flightStartDistance, flightTargetDistance, t);

            currentFocusOffset = Vector3.Lerp(flightStartFocusOffset, flightTargetFocusOffset, t);
            currentFocusOffset = ClampOffsetToCharacter(currentFocusOffset);

            targetX = currentX;
            targetY = currentY;
            targetDistance = distance;
            targetFocusOffset = currentFocusOffset;

            if (rawT >= 1.0f)
            {
                isFlying = false;
            }
        }
        else
        {
            float t = 1f - Mathf.Exp(-damping * dt);

            currentX = Mathf.Lerp(currentX, targetX, t);
            currentY = Mathf.Clamp(Mathf.Lerp(currentY, targetY, t), yMinLimit, yMaxLimit);
            distance = Mathf.Lerp(distance, targetDistance, t);

            currentFocusOffset = Vector3.Lerp(currentFocusOffset, targetFocusOffset, t);
            currentFocusOffset = ClampOffsetToCharacter(currentFocusOffset);
        }

        // Smooth character center tracking so loop resets or Mocopi step spikes glide instead of snapping the camera
        Vector3 rawCenter = GetCharacterCenter();
        if (!hasSmoothedCharacterCenter || Vector3.Distance(smoothedCharacterCenter, rawCenter) > 4.0f)
        {
            smoothedCharacterCenter = rawCenter;
            hasSmoothedCharacterCenter = true;
        }
        else
        {
            float centerT = 1f - Mathf.Exp(-20f * dt);
            smoothedCharacterCenter = Vector3.Lerp(smoothedCharacterCenter, rawCenter, centerT);
        }

        Vector3 pivotPoint = smoothedCharacterCenter + currentFocusOffset;

        Quaternion rotation = Quaternion.Euler(currentY, currentX, 0f);
        Vector3 finalPosition = rotation * new Vector3(0.0f, 0.0f, -distance) + pivotPoint;

        transform.rotation = rotation;
        transform.position = finalPosition;
    }

    /// <summary>
    /// Writes the current live orbit/pan/zoom camera view into the given SpatialAnnotation.
    /// </summary>
    public void WriteCurrentViewToAnnotation(SpatialAnnotation ann, bool markCustomView)
    {
        if (ann == null) return;
        if (cam == null) cam = GetComponent<Camera>() ?? Camera.main;

        if (!isFlying)
        {
            currentX = targetX;
            currentY = Mathf.Clamp(targetY, yMinLimit, yMaxLimit);
            distance = Mathf.Clamp(targetDistance, distanceMin, distanceMax);
            currentFocusOffset = ClampOffsetToCharacter(targetFocusOffset);

            Vector3 center = GetCharacterCenter();
            smoothedCharacterCenter = center;
            hasSmoothedCharacterCenter = true;

            Vector3 pivotPoint = center + currentFocusOffset;
            Quaternion rot = Quaternion.Euler(currentY, currentX, 0f);
            transform.rotation = rot;
            transform.position = rot * new Vector3(0.0f, 0.0f, -distance) + pivotPoint;
        }

        ann.cameraPosition = transform.position;
        ann.cameraRotation = transform.rotation;
        if (cam != null) ann.fieldOfView = cam.fieldOfView;
        ann.cameraPivotOffset = currentFocusOffset;
        ann.cameraOrbitDistance = distance;
        if (markCustomView)
        {
            ann.hasCustomCameraView = true;
        }
    }

    /// <summary>
    /// Returns true when the live camera has been rotated, panned, or zoomed away from the annotation's stored view.
    /// </summary>
    public bool HasMovedFromAnnotationView(SpatialAnnotation ann)
    {
        if (ann == null || isFlying) return false;

        Vector3 charCenter = GetCharacterCenter();
        Vector3 savedOffset;
        float savedDist;

        if (ann.hasCustomCameraView)
        {
            savedOffset = ClampOffsetToCharacter(ann.cameraPivotOffset);
            savedDist = ann.cameraOrbitDistance > 0.01f
                ? Mathf.Clamp(ann.cameraOrbitDistance, distanceMin, distanceMax)
                : Mathf.Clamp(Vector3.Distance(ann.cameraPosition, charCenter + savedOffset), distanceMin, distanceMax);
        }
        else
        {
            Vector3 livePinPos = Annotation3DMarker.GetLiveAnnotationWorldPosition(ann, out bool hasLive);
            Vector3 pinPos = hasLive ? livePinPos : (ann.cameraFocusPoint != Vector3.zero ? ann.cameraFocusPoint : charCenter);
            savedOffset = ClampOffsetToCharacter(pinPos - charCenter);
            savedDist = ann.cameraPosition != Vector3.zero
                ? Mathf.Clamp(Vector3.Distance(ann.cameraPosition, pinPos), distanceMin, focusedZoomDistance)
                : focusedZoomDistance;
        }

        if (Mathf.Abs(distance - savedDist) > 0.05f) return true;
        if (Vector3.Distance(currentFocusOffset, savedOffset) > 0.04f) return true;

        if (ann.cameraRotation != Quaternion.identity)
        {
            Quaternion analyticalRot = Quaternion.Euler(currentY, currentX, 0f);
            float angleDiff = Quaternion.Angle(analyticalRot, ann.cameraRotation);
            if (angleDiff > 1.8f) return true;
        }
        return false;
    }

    /// <summary>
    /// Smoothly glides the camera to the annotation's published camera view (or focuses on its pin if uncustomized).
    /// </summary>
    public void FlyToAnnotation(SpatialAnnotation ann, float customDuration = -1f)
    {
        if (ann == null) return;

        if (cam == null) cam = GetComponent<Camera>() ?? Camera.main;
        EnsureCloseInspectionNearClip();
        if (cam != null && ann.fieldOfView > 10f && ann.fieldOfView < 150f)
        {
            cam.fieldOfView = ann.fieldOfView;
        }

        Vector3 livePinPos = Annotation3DMarker.GetLiveAnnotationWorldPosition(ann, out bool hasLiveMarker);
        Vector3 pinPos = hasLiveMarker ? livePinPos : ann.cameraFocusPoint;
        if (pinPos == Vector3.zero)
        {
            // Fallback: search for spawned 3D marker
            GameObject mGO = GameObject.Find($"Marker_{ann.tagID}");
            if (mGO != null) pinPos = mGO.transform.position;
            else pinPos = GetCharacterCenter();
        }

        Vector3 charCenter = GetCharacterCenter();
        Vector3 targetOffset;
        float targetDist;

        if (ann.hasCustomCameraView)
        {
            targetOffset = ClampOffsetToCharacter(ann.cameraPivotOffset);
            if (ann.cameraOrbitDistance > 0.01f)
            {
                targetDist = Mathf.Clamp(ann.cameraOrbitDistance, distanceMin, distanceMax);
            }
            else if (ann.cameraPosition != Vector3.zero)
            {
                targetDist = Mathf.Clamp(Vector3.Distance(ann.cameraPosition, charCenter + targetOffset), distanceMin, distanceMax);
            }
            else
            {
                targetDist = distance;
            }
        }
        else
        {
            targetOffset = ClampOffsetToCharacter(pinPos - charCenter);

            // Default Sketchfab zoom: zoom in directly to where the number is on the character model
            targetDist = focusedZoomDistance;
            if (ann.cameraPosition != Vector3.zero)
            {
                float distFromSaved = Vector3.Distance(ann.cameraPosition, pinPos);
                // If the user was already closer, preserve close inspection; otherwise zoom in to focused distance
                targetDist = Mathf.Clamp(distFromSaved, distanceMin, focusedZoomDistance);
            }
        }

        float targetYaw = currentX;
        float targetPitch = currentY;

        if (ann.cameraRotation != Quaternion.identity)
        {
            targetYaw = ann.cameraRotation.eulerAngles.y;
            targetPitch = ann.cameraRotation.eulerAngles.x;
            if (targetPitch > 180f) targetPitch -= 360f;
            targetPitch = ClampAngle(targetPitch, yMinLimit, yMaxLimit);
        }
        else if (ann.cameraPosition != Vector3.zero)
        {
            Vector3 pivotRef = ann.hasCustomCameraView ? (charCenter + targetOffset) : pinPos;
            Vector3 viewDir = (pivotRef - ann.cameraPosition).normalized;
            if (viewDir.sqrMagnitude > 0.001f)
            {
                Quaternion lookRot = Quaternion.LookRotation(viewDir);
                targetYaw = lookRot.eulerAngles.y;
                targetPitch = lookRot.eulerAngles.x;
                if (targetPitch > 180f) targetPitch -= 360f;
                targetPitch = ClampAngle(targetPitch, yMinLimit, yMaxLimit);
            }
        }

        float duration = customDuration > 0f ? customDuration : transitionDuration;
        StartFlight(targetOffset, targetDist, targetYaw, targetPitch, duration);
    }

    /// <summary>
    /// Starts a smooth cinematic flight transition to the specified target state
    /// </summary>
    public void StartFlight(Vector3 destOffset, float destDistance, float destYaw, float destPitch, float duration)
    {
        isFlying = true;
        flightTime = 0f;
        currentFlightDuration = Mathf.Max(duration, 0.2f);

        flightStartFocusOffset = currentFocusOffset;
        flightTargetFocusOffset = ClampOffsetToCharacter(destOffset);

        flightStartDistance = distance;
        flightTargetDistance = Mathf.Clamp(destDistance, distanceMin, distanceMax);

        flightStartX = currentX;
        flightStartY = currentY;

        float clampedDestPitch = Mathf.Clamp(destPitch, yMinLimit, yMaxLimit);

        // Use shortest angular delta for yaw so camera never spins 360 degrees around
        flightDeltaX = Mathf.DeltaAngle(flightStartX, destYaw);
        flightDeltaY = clampedDestPitch - flightStartY;

        // Keep target aligned with current pose at flight start so immediate user cancel never snaps to destination
        targetFocusOffset = currentFocusOffset;
        targetDistance = distance;
        targetX = currentX;
        targetY = currentY;
    }

    /// <summary>
    /// Frames the entire character model in view (centers focus on character and sets full-body viewing distance)
    /// </summary>
    public void FrameCharacterModel(bool smooth = true)
    {
        if (smooth)
        {
            StartFlight(Vector3.zero, 2.4f, currentX, 10f, 0.75f);
        }
        else
        {
            isFlying = false;
            targetFocusOffset = Vector3.zero;
            currentFocusOffset = Vector3.zero;
            targetDistance = 2.4f;
            distance = 2.4f;
            targetY = 10f;
            currentY = 10f;
        }
    }

    /// <summary>
    /// Aligns camera to a saved annotation viewpoint smoothly and locks orbit center to the character model
    /// </summary>
    public void SnapToViewpoint(Vector3 camPos, Quaternion camRot, Vector3 focusPt, bool smooth = true)
    {
        Vector3 center = GetCharacterCenter();
        Vector3 targetOffset = (focusPt != Vector3.zero) ? ClampOffsetToCharacter(focusPt - center) : currentFocusOffset;
        Vector3 pivot = center + targetOffset;

        float targetDist = Mathf.Clamp(Vector3.Distance(camPos, pivot), distanceMin, focusedZoomDistance);

        float targetYaw = camRot.eulerAngles.y;
        float targetPitch = camRot.eulerAngles.x;
        if (targetPitch > 180f) targetPitch -= 360f;
        targetPitch = ClampAngle(targetPitch, yMinLimit, yMaxLimit);

        if (smooth)
        {
            StartFlight(targetOffset, targetDist, targetYaw, targetPitch, transitionDuration);
        }
        else
        {
            isFlying = false;
            currentFocusOffset = targetOffset;
            targetFocusOffset = targetOffset;
            distance = targetDist;
            targetDistance = targetDist;
            currentX = targetYaw;
            targetX = targetYaw;
            currentY = targetPitch;
            targetY = targetPitch;
        }
    }

    /// <summary>
    /// Gets the current live 3D center position of the active character model (e.g. hips/torso)
    /// </summary>
    public Vector3 GetCharacterCenter()
    {
        Transform charTransform = ResolveActiveCharacter();
        return GetCharacterCenterForTransform(charTransform);
    }

    private Vector3 GetCharacterCenterForTransform(Transform charTransform)
    {
        if (charTransform == null)
        {
            return (target != null) ? target.position : Vector3.up * 1.0f;
        }

        Animator anim = charTransform.GetComponent<Animator>() ?? charTransform.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips != null) return hips.position;

            Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            if (spine != null) return spine.position;
        }

        // If target is assigned and active, use its position directly
        if (target != null && target.gameObject.activeInHierarchy)
        {
            return target.position;
        }

        // Default: 1.0m above character ground position
        return charTransform.position + Vector3.up * 1.0f;
    }

    /// <summary>
    /// Clamps the focus offset so the orbit pivot remains on the character model without bucking during high kicks/jumps.
    /// </summary>
    public Vector3 ClampOffsetToCharacter(Vector3 localOffset)
    {
        Transform charTransform = ResolveActiveCharacter();
        Vector3 center = GetCharacterCenterForTransform(charTransform);

        float minOffsetY = -1.05f; // Ground / shoes
        float maxOffsetY = 0.95f;  // Head / above head
        float maxRadius = 2.0f;    // Allows framing outstretched limbs and side-by-side Coach comparison

        if (charTransform != null)
        {
            // Anchor minimum Y to turf/root level rather than airborne feet so jump/kick strokes never buck the camera
            float groundRelY = (charTransform.position.y - 0.10f) - center.y;
            minOffsetY = Mathf.Min(-0.95f, groundRelY);

            Animator anim = charTransform.GetComponent<Animator>() ?? charTransform.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    float headRelY = (head.position.y + 0.25f) - center.y;
                    maxOffsetY = Mathf.Max(0.85f, headRelY);
                }
            }
        }

        if (minOffsetY > maxOffsetY)
        {
            minOffsetY = -1.05f;
            maxOffsetY = 0.95f;
        }

        localOffset.y = Mathf.Clamp(localOffset.y, minOffsetY, maxOffsetY);
        localOffset.x = Mathf.Clamp(localOffset.x, -maxRadius, maxRadius);
        localOffset.z = Mathf.Clamp(localOffset.z, -maxRadius, maxRadius);
        return localOffset;
    }

    /// <summary>
    /// Resolves the currently active character model avatar in the scene dynamically
    /// </summary>
    public Transform ResolveActiveCharacter()
    {
        // 1. ReplayManager review avatar (the primary avatar being inspected/annotated)
        if (cachedReplayManager == null)
        {
            cachedReplayManager = Object.FindFirstObjectByType<ReplayManager>();
        }
        if (cachedReplayManager != null)
        {
            Animator primaryAnim = cachedReplayManager.GetActivePrimaryAnimator();
            if (primaryAnim != null && primaryAnim.gameObject.activeInHierarchy)
                return primaryAnim.transform;

            if (cachedReplayManager.isReviewMode && cachedReplayManager.replayAvatarAnimator != null && cachedReplayManager.replayAvatarAnimator.gameObject.activeInHierarchy)
                return cachedReplayManager.replayAvatarAnimator.transform;

            if (cachedReplayManager.liveAvatar != null && cachedReplayManager.liveAvatar.activeInHierarchy)
                return cachedReplayManager.liveAvatar.transform;

            if (cachedReplayManager.playerAnimator != null && cachedReplayManager.playerAnimator.gameObject.activeInHierarchy)
                return cachedReplayManager.playerAnimator.transform;
        }

        // 2. target Transform field (e.g. hips bone on avatar)
        if (target != null && target.gameObject.activeInHierarchy)
        {
            Animator animInParent = target.GetComponentInParent<Animator>();
            if (animInParent != null) return animInParent.transform;
            return target;
        }

        // 3. Any active humanoid Animator in the scene
        var animators = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None);
        foreach (var anim in animators)
        {
            if (anim != null && anim.gameObject.activeInHierarchy && anim.isHuman)
                return anim.transform;
        }

        // 4. CharacterModelSurface
        var cms = Object.FindFirstObjectByType<CharacterModelSurface>();
        if (cms != null && cms.gameObject.activeInHierarchy)
        {
            Animator rootAnim = cms.GetComponentInParent<Animator>();
            if (rootAnim != null) return rootAnim.transform;
            return cms.transform;
        }

        return target;
    }

    private float ClampAngle(float angle, float min, float max)
    {
        while (angle < -180f) angle += 360f;
        while (angle > 180f) angle -= 360f;
        return Mathf.Clamp(angle, min, max);
    }
}
