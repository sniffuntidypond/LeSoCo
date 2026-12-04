using UnityEngine;
using TMPro;
using LeSoCo.Serialization;
using UnityEngine.EventSystems;

namespace LeSoCo.UI
{
    [DefaultExecutionOrder(1100)]
    public class Annotation3DMarker : MonoBehaviour
    {
        public SpatialAnnotation annotationData;
        public TextMeshPro textMesh;
        public GameObject visualBubble;
        public AnnotationNoteCard noteCard;
        public bool isNoteOpen = false;

        [Header("Body Part Attachment")]
        public HumanBodyBones attachedBone = HumanBodyBones.LastBone;
        public Vector3 boneLocalPosition = Vector3.zero;
        public bool isCoachAnnotation = false;

        public static Annotation3DMarker ActiveMarker;

        private Camera mainCamera;
        private ReplayManager replayManager;
        public Renderer rimRenderer;
        public Renderer bubbleRenderer;
        private Color normalBubbleColor = new Color(0.2f, 0.22f, 0.28f, 0.85f);
        private Color activeBubbleColor = new Color(0.15f, 0.70f, 1.0f, 1.0f);
        private static readonly Color DefaultRimColor = new Color(0.55f, 0.55f, 0.58f, 0.85f);

        public const float OccludedOpacity = 0.22f;
        private const float NormalFacingDotThreshold = 0.02f;
        private const float CrossBoneOcclusionMargin = 0.065f;
        private const float SelfBoneOcclusionMargin = 0.06f;

        public bool IsOccluded { get; private set; }
        public float CurrentOpacityFactor { get; private set; } = 1f;
        private bool hasEvaluatedVisibility = false;
        private float lastAppliedOpacity = -1f;
        private bool lastAppliedOccluded = false;
        private bool lastAppliedNoteOpen = false;
        private static int lastPhysicsSyncFrame = -1;

        private void Start()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>();

            EnsureAlwaysOnTop();

            if (visualBubble != null)
            {
                if (bubbleRenderer == null) bubbleRenderer = visualBubble.GetComponent<Renderer>();
                if (bubbleRenderer != null)
                {
                    bubbleRenderer.material.color = isNoteOpen ? activeBubbleColor : normalBubbleColor;
                }
            }

            // Ensure note card is built
            if (noteCard == null && annotationData != null)
            {
                noteCard = GetComponentInChildren<AnnotationNoteCard>(true);
                if (noteCard == null)
                {
                    noteCard = AnnotationNoteCard.Build(this, annotationData);
                }
            }

            if (mainCamera != null)
            {
                UpdateVisibility(mainCamera);
            }
        }

        public void EnsureAlwaysOnTop()
        {
            if (visualBubble != null && bubbleRenderer == null)
            {
                bubbleRenderer = visualBubble.GetComponent<Renderer>();
            }

            if (rimRenderer == null)
            {
                Transform rimT = transform.Find("Rim");
                if (rimT != null)
                {
                    rimRenderer = rimT.GetComponent<Renderer>();
                }
                else
                {
                    for (int i = 0; i < transform.childCount; i++)
                    {
                        var child = transform.GetChild(i);
                        if (child.gameObject != visualBubble && (child.name.Contains("Rim") || child.name.Contains("Sphere")))
                        {
                            rimRenderer = child.GetComponent<Renderer>();
                            break;
                        }
                    }
                }
            }

            Shader unlitOverlay = Shader.Find("LeSoCo/AlwaysOnTopUnlit");
            if (unlitOverlay != null)
            {
                if (rimRenderer != null)
                {
                    if (rimRenderer.material == null || rimRenderer.material.shader != unlitOverlay)
                    {
                        Material m = new Material(unlitOverlay);
                        m.color = new Color(0.55f, 0.55f, 0.58f, 0.85f);
                        rimRenderer.material = m;
                    }
                    rimRenderer.material.renderQueue = 4000;
                    rimRenderer.sortingOrder = 0;
                }

                if (bubbleRenderer != null)
                {
                    if (bubbleRenderer.material == null || bubbleRenderer.material.shader != unlitOverlay)
                    {
                        Material m = new Material(unlitOverlay);
                        m.color = isNoteOpen ? activeBubbleColor : normalBubbleColor;
                        bubbleRenderer.material = m;
                    }
                    bubbleRenderer.material.renderQueue = 4001;
                    bubbleRenderer.sortingOrder = 1;
                }
            }

            ApplyTextOverlay();
            NormalizePinGeometry();
        }

        public void NormalizePinGeometry()
        {
            if (rimRenderer != null)
            {
                rimRenderer.transform.localPosition = Vector3.zero;
                rimRenderer.transform.localScale = new Vector3(0.112f, 0.112f, 0.001f);
            }

            Transform bubbleT = visualBubble != null ? visualBubble.transform : (bubbleRenderer != null ? bubbleRenderer.transform : null);
            if (bubbleT != null)
            {
                bubbleT.localPosition = Vector3.zero;
                bubbleT.localScale = new Vector3(0.100f, 0.100f, 0.001f);
            }

            if (textMesh != null)
            {
                textMesh.transform.localPosition = Vector3.zero;
            }
        }

        public void ApplyTextOverlay()
        {
            if (textMesh == null)
            {
                textMesh = GetComponentInChildren<TextMeshPro>(true);
            }
            if (textMesh == null) return;

            // Make sure the number is displayed
            int tagNum = 1;
            if (annotationData != null)
            {
                tagNum = annotationData.tagID;
                textMesh.text = tagNum.ToString();
            }

            Shader tmpOverlay = Shader.Find("TextMeshPro/Distance Field Overlay");
            if (tmpOverlay == null) tmpOverlay = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay");
            if (tmpOverlay != null)
            {
                Material baseMat = textMesh.font != null ? textMesh.font.material : textMesh.fontSharedMaterial;
                if (baseMat != null && (textMesh.fontSharedMaterial == null || textMesh.fontSharedMaterial.shader != tmpOverlay))
                {
                    Material m = new Material(baseMat);
                    m.shader = tmpOverlay;
                    m.renderQueue = 4005;
                    textMesh.fontSharedMaterial = m;
                }
            }

            textMesh.fontSize = tagNum >= 10 ? 0.46f : 0.62f;
            textMesh.fontStyle = FontStyles.Bold;
            textMesh.alignment = TextAlignmentOptions.Center;
            textMesh.enableWordWrapping = false;
            textMesh.overflowMode = TextOverflowModes.Overflow;
            textMesh.color = Color.white;
            textMesh.outlineWidth = 0.22f;
            textMesh.outlineColor = Color.black;
            textMesh.sortingOrder = 5;

            if (textMesh.fontSharedMaterial != null)
            {
                textMesh.fontSharedMaterial.renderQueue = 4005;
            }
            if (textMesh.renderer != null && textMesh.renderer.sharedMaterial != null)
            {
                textMesh.renderer.sharedMaterial.renderQueue = 4005;
            }

            if (hasEvaluatedVisibility)
            {
                ApplyMarkerOpacityVisuals(force: true);
            }
        }

        private int openedFrameIndex = -1;

        private int lastClickFrame = -1;
        private Vector2 pointerDownScreenPos;
        private bool pendingOutsideClickCheck = false;
        private Vector2 pinDownScreenPos;
        private bool pendingPinClick = false;
        private const float MaxClickDragThresholdPx = 6f;

        private void Update()
        {
            var annoMgr = AnnotationManager.Instance;
            bool isEditingCamView = annoMgr != null && annoMgr.IsEditingCameraView;
            bool toolOrPlacementBusy = annoMgr != null && (annoMgr.IsAnyDrawingToolActive || annoMgr.IsPlacementActive || isEditingCamView);

            if (Input.GetMouseButtonDown(0) && !toolOrPlacementBusy)
            {
                // Latch potential click on this marker pin, but wait for MouseButtonUp so orbit drags never trigger camera flights
                if (IsMouseOverThisMarker())
                {
                    pendingPinClick = true;
                    pinDownScreenPos = Input.mousePosition;
                    pendingOutsideClickCheck = false;
                    return;
                }
                else
                {
                    pendingPinClick = false;
                }
            }
            else if (Input.GetMouseButtonUp(0) && pendingPinClick)
            {
                pendingPinClick = false;
                if (!toolOrPlacementBusy && Vector2.Distance((Vector2)Input.mousePosition, pinDownScreenPos) <= MaxClickDragThresholdPx)
                {
                    HandleMarkerClick();
                    return;
                }
            }

            if (ActiveMarker == this && isNoteOpen)
            {
                // Pressing Escape exits inline edit first, or closes the active note
                if (Input.GetKeyDown(KeyCode.Escape) && !SaveReminderPrompt.IsOpen && !MotionSavedPrompt.IsOpen && !MotionStagesPrompt.IsOpen)
                {
                    if (annoMgr != null && (annoMgr.IsPlacementActive || annoMgr.IsEditingCameraView)) return;

                    if (noteCard != null && noteCard.IsEditingInline)
                    {
                        noteCard.CancelInlineEdit();
                        return;
                    }

                    CloseNote();
                    return;
                }

                // Distinguish a quick empty-space click from a left-mouse camera orbit drag
                if (Input.GetMouseButtonDown(0) && !toolOrPlacementBusy)
                {
                    if (Time.frameCount == openedFrameIndex)
                    {
                        pendingOutsideClickCheck = false;
                        return;
                    }

                    bool isInlineEditing = noteCard != null && noteCard.IsEditingInline;
                    pendingOutsideClickCheck = !isInlineEditing;
                    pointerDownScreenPos = Input.mousePosition;
                }
                else if (Input.GetMouseButtonUp(0) && pendingOutsideClickCheck)
                {
                    pendingOutsideClickCheck = false;
                    if (!toolOrPlacementBusy && Vector2.Distance((Vector2)Input.mousePosition, pointerDownScreenPos) <= MaxClickDragThresholdPx)
                    {
                        CheckClickOutsideToClose();
                    }
                }
            }
            else
            {
                pendingOutsideClickCheck = false;
            }
        }

        private bool IsMouseOverThisMarker()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return false;

            // Don't intercept if clicking 2D screen UI or any 3D AnnotationNoteCard UI
            if (EventSystem.current != null)
            {
                PointerEventData ped = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
                var results = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(ped, results);
                foreach (var res in results)
                {
                    if (res.gameObject == null) continue;
                    if (res.gameObject.GetComponentInParent<AnnotationNoteCard>() != null)
                    {
                        return false; // Let NoteCard UI buttons and input fields receive the click
                    }
                    Canvas c = res.gameObject.GetComponentInParent<Canvas>();
                    if (c != null && c.renderMode != RenderMode.WorldSpace)
                    {
                        return false; // Screen UI in the way (Toolbox, Slider, etc.)
                    }
                }
            }

            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            return GetTopmostMarkerUnderRay(ray) == this;
        }

        private static Annotation3DMarker GetTopmostMarkerUnderRay(Ray ray)
        {
            RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
            if (hits == null || hits.Length == 0) return null;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            Annotation3DMarker firstOccluded = null;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.transform == null) continue;
                if (h.transform.GetComponentInParent<AnnotationNoteCard>() != null) continue;

                var marker = h.transform.GetComponentInParent<Annotation3DMarker>();
                if (marker == null) continue;

                if (!marker.IsOccluded)
                {
                    return marker;
                }

                if (firstOccluded == null)
                {
                    firstOccluded = marker;
                }
            }

            return firstOccluded;
        }

        public void HandleMarkerClick()
        {
            if (Time.frameCount == lastClickFrame) return;
            lastClickFrame = Time.frameCount;

            if (annotationData == null) return;

            Debug.Log($"[Annotation3DMarker] Clicked number marker #{annotationData.tagID}: {annotationData.title}");

            if (isNoteOpen)
            {
                // If already open, clicking the number closes the note and drawing together
                CloseNote();
            }
            else
            {
                // If closed, clicking the number pops up the note, drawing, and toolbox edit view together
                SelectMarker();
                OpenNote(syncToToolboxForEdit: true);
            }
        }

        private void CheckClickOutsideToClose()
        {
            // 1. Check if clicking on UI
            if (EventSystem.current != null)
            {
                PointerEventData ped = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
                var results = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(ped, results);

                bool hitNoteCardUI = false;
                bool hitScreenUI = false;

                foreach (var res in results)
                {
                    if (res.gameObject == null) continue;

                    // If clicked on this marker or its note card UI
                    if (res.gameObject.transform.IsChildOf(transform) ||
                        (noteCard != null && res.gameObject.transform.IsChildOf(noteCard.transform)))
                    {
                        hitNoteCardUI = true;
                        break;
                    }
                    else
                    {
                        // Check if it's a 2D screen Canvas (e.g. Toolbox, Timeline, Menu)
                        Canvas c = res.gameObject.GetComponentInParent<Canvas>();
                        if (c != null && c.renderMode != RenderMode.WorldSpace)
                        {
                            hitScreenUI = true;
                        }
                    }
                }

                if (hitNoteCardUI)
                {
                    return; // Clicked on note card UI -> keep open
                }

                if (hitScreenUI)
                {
                    return; // Clicked on 2D Screen UI -> keep open
                }
            }

            // 2. 3D Raycast check
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null)
            {
                Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
                RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
                foreach (var h in hits)
                {
                    // If clicked on this marker or its note card collider
                    if (h.transform != null && (h.transform.IsChildOf(transform) || 
                        (noteCard != null && h.transform.IsChildOf(noteCard.transform))))
                    {
                        return; // Clicked on this pin or note card -> keep open
                    }

                    // If clicked on another 3D marker, let that marker's click handler open it
                    if (h.collider != null && h.collider.GetComponentInParent<Annotation3DMarker>() != null)
                    {
                        return;
                    }
                }
            }

            // Clicked on empty space (sky, ground, character model off-pin, etc.) -> Close note!
            CloseNote();
        }

        private const float MaxMarkerNearClip = 0.03f;

        private void LateUpdate()
        {
            if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>();

            // Keep this marker attached to its exact anatomical bone on the active avatar every frame
            SyncBodyPartAttachment();

            if (mainCamera == null) mainCamera = Camera.main;

            if (mainCamera != null)
            {
                if (mainCamera.nearClipPlane > MaxMarkerNearClip)
                {
                    mainCamera.nearClipPlane = MaxMarkerNearClip;
                }

                // Align billboard parallel to camera view plane so pin and note card stay flat & face camera cleanly
                transform.rotation = mainCamera.transform.rotation;

                // Turn markers transparent when facing away or occluded behind the character so they don't obstruct the view or other annotations
                UpdateVisibility(mainCamera);
            }
        }

        public void UpdateVisibility(Camera cam)
        {
            if (cam == null) return;

            bool occluded = EvaluateCameraOcclusion(cam);
            IsOccluded = occluded;
            float targetFactor = occluded ? OccludedOpacity : 1f;

            if (!hasEvaluatedVisibility || !Application.isPlaying || Time.unscaledDeltaTime <= 0f)
            {
                CurrentOpacityFactor = targetFactor;
                hasEvaluatedVisibility = true;
            }
            else
            {
                CurrentOpacityFactor = Mathf.MoveTowards(CurrentOpacityFactor, targetFactor, Time.unscaledDeltaTime * 8f);
            }

            ApplyMarkerOpacityVisuals();
        }

        public bool EvaluateCameraOcclusion(Camera cam)
        {
            if (cam == null) return false;

            Vector3 markerPos = transform.position;
            Vector3 toCam = cam.transform.position - markerPos;
            float distToCam = toCam.magnitude;
            if (distToCam <= 1e-4f) return false;
            Vector3 toCamDir = toCam / distToCam;

            // 1. Surface-normal back-face check: pin turned to the away-facing side of the body part
            bool hasValidNormal = annotationData != null && annotationData.boneLocalNormal.sqrMagnitude > 1e-4f;
            if (hasValidNormal)
            {
                Vector3 worldNormal = transform.parent != null
                    ? transform.parent.TransformDirection(annotationData.boneLocalNormal)
                    : annotationData.boneLocalNormal;
                if (worldNormal.sqrMagnitude > 1e-6f)
                {
                    worldNormal.Normalize();
                    if (Vector3.Dot(worldNormal, toCamDir) < NormalFacingDotThreshold)
                    {
                        return true;
                    }
                }
                else
                {
                    hasValidNormal = false;
                }
            }

            // 2. Line-of-sight occlusion check against character body colliders (another limb/torso in front)
            if (distToCam <= 0.06f) return false;

            if (lastPhysicsSyncFrame != Time.frameCount)
            {
                Physics.SyncTransforms();
                lastPhysicsSyncFrame = Time.frameCount;
            }

            Animator ownerAnim = transform.parent != null ? transform.parent.GetComponentInParent<Animator>() : null;
            if (ownerAnim == null)
            {
                if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>();
                ownerAnim = CharacterHitboxHelper.ResolveAnimatorForClip(replayManager, isCoachAnnotation);
            }

            Vector3 camPos = cam.transform.position;
            Vector3 rayDir = -toCamDir;
            RaycastHit[] hits = Physics.RaycastAll(camPos, rayDir, distToCam);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (h.collider.GetComponentInParent<Annotation3DMarker>() != null ||
                    h.collider.GetComponentInParent<AnnotationNoteCard>() != null)
                {
                    continue;
                }

                CharacterModelSurface cms = h.collider.GetComponentInParent<CharacterModelSurface>();
                if (cms == null) continue;

                if (cms.rootAnimator != null)
                {
                    if (!CharacterHitboxHelper.IsAnimatorRendered(cms.rootAnimator)) continue;
                    if (ownerAnim != null && cms.rootAnimator != ownerAnim) continue;
                }

                bool isSameBone = attachedBone != HumanBodyBones.LastBone && IsSameBoneOrAdjacentFoot(cms.boneType, attachedBone);
                if (isSameBone)
                {
                    if (!hasValidNormal && h.distance < distToCam - SelfBoneOcclusionMargin)
                    {
                        return true;
                    }
                    continue;
                }

                if (h.distance < distToCam - CrossBoneOcclusionMargin)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSameBoneOrAdjacentFoot(HumanBodyBones hitBone, HumanBodyBones pinBone)
        {
            if (hitBone == pinBone) return true;
            if ((hitBone == HumanBodyBones.LeftFoot && pinBone == HumanBodyBones.LeftToes) ||
                (hitBone == HumanBodyBones.LeftToes && pinBone == HumanBodyBones.LeftFoot))
            {
                return true;
            }
            if ((hitBone == HumanBodyBones.RightFoot && pinBone == HumanBodyBones.RightToes) ||
                (hitBone == HumanBodyBones.RightToes && pinBone == HumanBodyBones.RightFoot))
            {
                return true;
            }
            return false;
        }

        private void ApplyMarkerOpacityVisuals(bool force = false)
        {
            if (!force &&
                Mathf.Abs(lastAppliedOpacity - CurrentOpacityFactor) < 0.002f &&
                lastAppliedOccluded == IsOccluded &&
                lastAppliedNoteOpen == isNoteOpen)
            {
                return;
            }

            lastAppliedOpacity = CurrentOpacityFactor;
            lastAppliedOccluded = IsOccluded;
            lastAppliedNoteOpen = isNoteOpen;

            // Keep visible markers strictly above occluded markers so faded back-side pins never cover front-side pins
            int rimQueue = IsOccluded ? 3990 : 4000;
            int bubbleQueue = IsOccluded ? 3991 : 4001;
            int textQueue = IsOccluded ? 3995 : 4005;

            if (rimRenderer != null && rimRenderer.material != null)
            {
                Color rc = DefaultRimColor;
                rc.a *= CurrentOpacityFactor;
                rimRenderer.material.color = rc;
                rimRenderer.material.renderQueue = rimQueue;
                rimRenderer.sortingOrder = 0;
            }

            if (bubbleRenderer != null && bubbleRenderer.material != null)
            {
                Color bc = isNoteOpen ? activeBubbleColor : normalBubbleColor;
                bc.a *= CurrentOpacityFactor;
                bubbleRenderer.material.color = bc;
                bubbleRenderer.material.renderQueue = bubbleQueue;
                bubbleRenderer.sortingOrder = 1;
            }

            if (textMesh != null)
            {
                float textAlpha = CurrentOpacityFactor < 0.99f
                    ? Mathf.Lerp(0.28f, 1f, Mathf.InverseLerp(OccludedOpacity, 1f, CurrentOpacityFactor))
                    : 1f;
                float outlineAlpha = CurrentOpacityFactor < 0.99f ? textAlpha * 0.45f : 1f;

                textMesh.color = new Color(1f, 1f, 1f, textAlpha);
                textMesh.outlineColor = new Color(0f, 0f, 0f, outlineAlpha);
                textMesh.sortingOrder = 5;

                if (textMesh.fontSharedMaterial != null)
                {
                    textMesh.fontSharedMaterial.renderQueue = textQueue;
                }
                if (textMesh.renderer != null && textMesh.renderer.sharedMaterial != null)
                {
                    textMesh.renderer.sharedMaterial.renderQueue = textQueue;
                }
            }
        }

        public void SyncBodyPartAttachment(Animator explicitAnim = null)
        {
            Animator targetAnim = explicitAnim != null
                ? explicitAnim
                : CharacterHitboxHelper.ResolveAnimatorForClip(replayManager, isCoachAnnotation);

            if (attachedBone == HumanBodyBones.LastBone && annotationData != null)
            {
                if (annotationData.TryGetAttachedBone(out HumanBodyBones savedBone))
                {
                    attachedBone = savedBone;
                    boneLocalPosition = annotationData.boneLocalPosition;
                }
                else if (targetAnim != null && targetAnim.isHuman)
                {
                    if (CharacterHitboxHelper.TrySnapToNearestBodySurface(targetAnim, annotationData.cameraFocusPoint, out var attach) && attach.isValid)
                    {
                        attachedBone = attach.boneType;
                        boneLocalPosition = attach.boneLocalPosition;
                        annotationData.hasBoneAttachment = true;
                        annotationData.attachedBoneName = attachedBone.ToString();
                        annotationData.boneLocalPosition = boneLocalPosition;
                        annotationData.boneLocalNormal = attach.boneLocalNormal;
                        annotationData.bodyPartName = attach.bodyPartName;
                    }
                }
            }

            if (targetAnim != null && targetAnim.isHuman && attachedBone != HumanBodyBones.LastBone)
            {
                Transform desiredBone = targetAnim.GetBoneTransform(attachedBone);
                if (desiredBone != null)
                {
                    if (transform.parent != desiredBone)
                    {
                        transform.SetParent(desiredBone, false);
                    }
                    transform.localPosition = boneLocalPosition;

                    float parentUniformScale = Mathf.Abs(desiredBone.lossyScale.y);
                    float invScale = parentUniformScale > 1e-4f ? (1f / parentUniformScale) : 1f;
                    transform.localScale = Vector3.one * invScale;
                }
            }
        }

        public static Vector3 GetLiveAnnotationWorldPosition(SpatialAnnotation data, out bool foundLiveMarker)
        {
            foundLiveMarker = false;
            if (data == null) return Vector3.zero;

            var markers = Object.FindObjectsByType<Annotation3DMarker>(FindObjectsSortMode.None);
            for (int i = 0; i < markers.Length; i++)
            {
                var m = markers[i];
                if (m != null && m.annotationData == data)
                {
                    m.SyncBodyPartAttachment();
                    foundLiveMarker = true;
                    return m.transform.position;
                }
            }
            for (int i = 0; i < markers.Length; i++)
            {
                var m = markers[i];
                if (m != null && m.annotationData != null && m.annotationData.tagID == data.tagID)
                {
                    m.SyncBodyPartAttachment();
                    foundLiveMarker = true;
                    return m.transform.position;
                }
            }

            return data.cameraFocusPoint;
        }


        /// <summary>
        /// Called when the user clicks on the note card itself
        /// </summary>
        public void OnNoteClicked()
        {
            Debug.Log($"[Annotation3DMarker] Clicked note card for #{annotationData?.tagID}: {annotationData?.title}");
            if (!isNoteOpen)
            {
                SelectMarker();
                OpenNote(syncToToolboxForEdit: true);
            }
            else if (AnnotationManager.Instance != null &&
                     annotationData != null &&
                     AnnotationManager.Instance.EditingAnnotation != annotationData)
            {
                AnnotationManager.Instance.BeginEditingAnnotation(annotationData, this, openInlineOnCard: false);
            }

            if (noteCard != null)
            {
                noteCard.SetHighlight(true);
            }
        }

        /// <summary>
        /// Synchronizes the 3D camera, timeline scrubber, drawn elements, and toolbox with this annotation
        /// </summary>
        public void SelectMarker()
        {
            if (annotationData == null) return;

            // 1. Scrub timeline to annotation frame
            if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>();
            if (replayManager != null)
            {
                replayManager.ForceScrub(annotationData.frameIndex);
            }

            // 2. Smoothly flow camera and zoom into the selected number pin (Sketchfab style)
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null)
            {
                var orbitCam = mainCamera.GetComponent<CoachOrbitCamera>();
                if (orbitCam != null)
                {
                    orbitCam.FlyToAnnotation(annotationData);
                }
                else if (annotationData.cameraPosition != Vector3.zero)
                {
                    mainCamera.transform.position = annotationData.cameraPosition;
                    mainCamera.transform.rotation = annotationData.cameraRotation;
                    mainCamera.fieldOfView = annotationData.fieldOfView;
                }
            }

            // 3. Show drawing lines on character model
            if (AnnotationManager.Instance != null)
            {
                AnnotationManager.Instance.DisplayAnnotationLines(annotationData);
            }

            // 4. Update ReplayControllerPanel timeline markers and title
            var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
            if (ctrl != null)
            {
                ctrl.SelectAnnotation(annotationData);
            }
        }

        /// <summary>
        /// Opens the note card on the character model and closes other notes
        /// </summary>
        public void OpenNote(bool syncToToolboxForEdit = true)
        {
            CloseAllOtherNotes(this);

            isNoteOpen = true;
            ActiveMarker = this;
            openedFrameIndex = Time.frameCount;

            if (noteCard != null)
            {
                noteCard.gameObject.SetActive(true);
                noteCard.Refresh();
                noteCard.SetHighlight(true);
            }

            // Highlight number bubble on character model
            if (bubbleRenderer != null)
            {
                ApplyMarkerOpacityVisuals(force: true);
            }

            // Pop up drawing strokes and sync with AnnotationToolboxPanel if requested
            if (AnnotationManager.Instance != null && annotationData != null)
            {
                if (syncToToolboxForEdit)
                {
                    AnnotationManager.Instance.BeginEditingAnnotation(annotationData, this, openInlineOnCard: false);
                }
                else
                {
                    AnnotationManager.Instance.DisplayAnnotationLines(annotationData);
                }
            }
        }

        /// <summary>
        /// Closes the note card on the character model
        /// </summary>
        public void CloseNote()
        {
            isNoteOpen = false;

            if (noteCard != null)
            {
                if (noteCard.IsEditingInline)
                {
                    noteCard.ExitInlineEditWithoutSaving();
                }
                noteCard.SetHighlight(false);
                noteCard.gameObject.SetActive(false);
            }

            // Reset number bubble color
            if (bubbleRenderer != null)
            {
                ApplyMarkerOpacityVisuals(force: true);
            }

            if (ActiveMarker == this)
            {
                ActiveMarker = null;
            }

            // Also close and clear drawing lines on the screen/character & exit Edit Mode if editing this note
            if (AnnotationManager.Instance != null)
            {
                if (AnnotationManager.Instance.EditingAnnotation == annotationData)
                {
                    AnnotationManager.Instance.CancelEditingAnnotation(closeMarkerNote: false);
                }
                AnnotationManager.Instance.ClearDrawing();
                AnnotationManager.Instance.ResetToolboxInputs();
            }
        }

        /// <summary>
        /// Toggles note card visibility
        /// </summary>
        public void ToggleNote()
        {
            if (isNoteOpen)
            {
                CloseNote();
            }
            else
            {
                OpenNote(syncToToolboxForEdit: true);
            }
        }

        /// <summary>
        /// Updates the text and pin number shown in the marker and note card
        /// </summary>
        public void RefreshNoteContent()
        {
            ApplyTextOverlay();
            if (noteCard != null)
            {
                noteCard.Refresh();
            }
        }

        /// <summary>
        /// Closes all other notes in the scene so only one note is active at a time
        /// </summary>
        public static void CloseAllOtherNotes(Annotation3DMarker except = null)
        {
            var markers = Object.FindObjectsByType<Annotation3DMarker>(FindObjectsSortMode.None);
            foreach (var m in markers)
            {
                if (m != null && m != except && m.isNoteOpen)
                {
                    m.CloseNote();
                }
            }
        }

        /// <summary>
        /// Finds the marker for the given annotation data and opens its note
        /// </summary>
        public static void OpenMarkerForAnnotation(SpatialAnnotation data, bool syncToToolboxForEdit = true)
        {
            if (data == null) return;
            var markers = Object.FindObjectsByType<Annotation3DMarker>(FindObjectsSortMode.None);
            foreach (var m in markers)
            {
                if (m != null && (m.annotationData == data || (m.annotationData != null && m.annotationData.tagID == data.tagID)))
                {
                    m.OpenNote(syncToToolboxForEdit);
                    return;
                }
            }
        }

        public static Annotation3DMarker SpawnMarker(SpatialAnnotation data, Transform parentBone = null, bool isCoachAnnotation = false)
        {
            GameObject markerGO = new GameObject($"Marker_{data.tagID}");
            markerGO.transform.position = data.cameraFocusPoint;

            ReplayManager replayMgr = Object.FindFirstObjectByType<ReplayManager>();
            Animator targetAnim = parentBone != null
                ? parentBone.GetComponentInParent<Animator>()
                : CharacterHitboxHelper.ResolveAnimatorForClip(replayMgr, isCoachAnnotation);

            HumanBodyBones resolvedBoneType = HumanBodyBones.LastBone;
            Vector3 resolvedLocalPos = Vector3.zero;
            Transform targetBone = parentBone;

            if (data != null && data.TryGetAttachedBone(out HumanBodyBones savedBone))
            {
                resolvedBoneType = savedBone;
                resolvedLocalPos = data.boneLocalPosition;
                if (targetAnim != null && targetAnim.isHuman)
                {
                    Transform mapped = targetAnim.GetBoneTransform(savedBone);
                    if (mapped != null) targetBone = mapped;
                }
            }
            else if (parentBone != null && targetAnim != null && targetAnim.isHuman)
            {
                foreach (HumanBodyBones b in System.Enum.GetValues(typeof(HumanBodyBones)))
                {
                    if (b == HumanBodyBones.LastBone) continue;
                    if (targetAnim.GetBoneTransform(b) == parentBone)
                    {
                        resolvedBoneType = b;
                        break;
                    }
                }
                resolvedLocalPos = parentBone.InverseTransformPoint(data.cameraFocusPoint);
                if (data != null && resolvedBoneType != HumanBodyBones.LastBone)
                {
                    data.hasBoneAttachment = true;
                    data.attachedBoneName = resolvedBoneType.ToString();
                    data.boneLocalPosition = resolvedLocalPos;
                }
            }
            else if (targetAnim != null && targetAnim.isHuman && data != null)
            {
                if (CharacterHitboxHelper.TrySnapToNearestBodySurface(targetAnim, data.cameraFocusPoint, out var attach) && attach.isValid)
                {
                    resolvedBoneType = attach.boneType;
                    resolvedLocalPos = attach.boneLocalPosition;
                    targetBone = attach.boneTransform;
                    data.hasBoneAttachment = true;
                    data.attachedBoneName = resolvedBoneType.ToString();
                    data.boneLocalPosition = resolvedLocalPos;
                    data.boneLocalNormal = attach.boneLocalNormal;
                    data.bodyPartName = attach.bodyPartName;
                    data.cameraFocusPoint = attach.surfaceWorldPoint;
                }
            }

            if (targetBone == null && data != null)
            {
                targetBone = CharacterHitboxHelper.FindNearestBoneOnAnimator(targetAnim, data.cameraFocusPoint, out resolvedBoneType);
                if (targetBone != null)
                {
                    resolvedLocalPos = targetBone.InverseTransformPoint(data.cameraFocusPoint);
                }
            }

            if (targetBone != null)
            {
                markerGO.transform.SetParent(targetBone, false);
                markerGO.transform.localPosition = resolvedLocalPos;
                float parentUniformScale = Mathf.Abs(targetBone.lossyScale.y);
                float invScale = parentUniformScale > 1e-4f ? (1f / parentUniformScale) : 1f;
                markerGO.transform.localScale = Vector3.one * invScale;
            }

            // 1. Outer Rim (Flat camera-facing disc so perspective projection never elongates into an oval)
            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rim.name = "Rim";
            rim.transform.SetParent(markerGO.transform, false);
            rim.transform.localPosition = Vector3.zero;
            rim.transform.localScale = new Vector3(0.112f, 0.112f, 0.001f);
            Collider rimCol = rim.GetComponent<Collider>();
            if (rimCol != null) Destroy(rimCol);

            Shader unlitOverlayShader = Shader.Find("LeSoCo/AlwaysOnTopUnlit");
            if (unlitOverlayShader == null) unlitOverlayShader = Shader.Find("Sprites/Default");

            Renderer rimRend = rim.GetComponent<Renderer>();
            if (rimRend != null)
            {
                Material rimMat = new Material(unlitOverlayShader);
                rimMat.color = new Color(0.55f, 0.55f, 0.58f, 0.85f);
                rimMat.renderQueue = 4000;
                rimRend.material = rimMat;
                rimRend.sortingOrder = 0;
            }

            // 2. Inner Circle (Co-planar dark charcoal core; layered via renderQueue without Z parallax)
            GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.name = "Bubble";
            bubble.transform.SetParent(markerGO.transform, false);
            bubble.transform.localPosition = Vector3.zero;
            bubble.transform.localScale = new Vector3(0.100f, 0.100f, 0.001f);
            
            Collider defaultCol = bubble.GetComponent<Collider>();
            if (defaultCol != null) Destroy(defaultCol);

            Renderer bRend = bubble.GetComponent<Renderer>();
            if (bRend != null)
            {
                Material bMat = new Material(unlitOverlayShader);
                bMat.color = new Color(0.20f, 0.20f, 0.22f, 0.98f);
                bMat.renderQueue = 4001;
                bRend.material = bMat;
                bRend.sortingOrder = 1;
            }
            
            // Tuned click collider for the pin
            SphereCollider col = markerGO.AddComponent<SphereCollider>();
            col.radius = 0.15f;

            // 3. Number Text centered strictly at the marker pivot (Z = 0 => zero parallax shift on camera rotation)
            GameObject textGO = new GameObject("Text");
            textGO.transform.SetParent(markerGO.transform, false);
            textGO.transform.localPosition = Vector3.zero;
            TextMeshPro tmp = textGO.AddComponent<TextMeshPro>();
            tmp.text = data.tagID.ToString();
            tmp.fontSize = 0.62f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = Color.black;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.sortingOrder = 5;
            
            Annotation3DMarker marker = markerGO.AddComponent<Annotation3DMarker>();
            marker.annotationData = data;
            marker.attachedBone = resolvedBoneType;
            marker.boneLocalPosition = resolvedLocalPos;
            marker.isCoachAnnotation = isCoachAnnotation;
            marker.textMesh = tmp;
            marker.rimRenderer = rimRend;
            marker.visualBubble = bubble;
            marker.bubbleRenderer = bRend;

            // Apply overlay shader to text and wire styling
            marker.ApplyTextOverlay();

            // Initial alignment facing camera
            Camera cam = Camera.main;
            if (cam != null)
            {
                if (cam.nearClipPlane > MaxMarkerNearClip)
                {
                    cam.nearClipPlane = MaxMarkerNearClip;
                }
                markerGO.transform.rotation = cam.transform.rotation;
                marker.UpdateVisibility(cam);
            }

            // Build Note Card right away
            marker.noteCard = AnnotationNoteCard.Build(marker, data);

            return marker;
        }
    }
}
