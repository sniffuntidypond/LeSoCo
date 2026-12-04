using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

namespace LeSoCo.UI
{
    /// <summary>
    /// Manages Sketchfab-style note placement on the 3D character model.
    /// Asks the user where they want to add the note on the character model,
    /// displays an interactive surface preview pin, and guarantees the note is placed ONLY on the character model.
    /// </summary>
    public class AnnotationPlacementController : MonoBehaviour
    {
        public bool isPlacing = false;
        public int placingTagID = 1;

        private System.Action<Vector3, Transform, Vector3> onPlacedCallback;
        private System.Action onCancelledCallback;
        private string activeBannerTitle;
        private bool isRelocatingExisting = false;
        public bool IsRelocatingExisting => isRelocatingExisting;
        public HumanBodyBones LastPlacedBoneType { get; private set; } = HumanBodyBones.LastBone;
        public string LastPlacedBodyPartName { get; private set; } = "";

        private Camera mainCamera;
        private GameObject bannerGO;
        private TextMeshProUGUI bannerTitleText;
        private TextMeshProUGUI bannerSubText;
        private Outline bannerOutline;
        private GameObject previewPinGO;
        private TextMeshPro previewPinTMP;
        private Renderer previewPinRenderer;

        private float warningTimer = 0f;
        private string defaultSubtext = "Move cursor over character • Drag to orbit • Click to place • Esc to cancel";
        private Coroutine warningBannerCoroutine;
        private bool pendingPlaceClick = false;
        private bool isDraggingCamera = false;
        private Vector2 placeDownScreenPos;
        private const float MaxPlaceDragThresholdPx = 6f;

        private void Awake()
        {
            mainCamera = Camera.main;
            EnsureBannerUI();
            EnsurePreviewPin();
        }

        private void Start()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            CharacterHitboxHelper.EnsureCharacterColliders();
        }

        /// <summary>
        /// Begins Sketchfab placement mode for Note #tagID (new placement or relocating an existing note).
        /// </summary>
        public void StartPlacement(
            int tagID,
            System.Action<Vector3, Transform, Vector3> onPlaced,
            System.Action onCancelled,
            string customBannerTitle = null,
            bool relocatingExisting = false)
        {
            isPlacing = true;
            placingTagID = tagID;
            onPlacedCallback = onPlaced;
            onCancelledCallback = onCancelled;
            isRelocatingExisting = relocatingExisting;
            pendingPlaceClick = false;
            isDraggingCamera = false;
            activeBannerTitle = !string.IsNullOrEmpty(customBannerTitle)
                ? customBannerTitle
                : $"Click on the character model to place Note #{tagID}";

            if (mainCamera == null) mainCamera = Camera.main;
            CharacterHitboxHelper.EnsureCharacterColliders();

            EnsureBannerUI();
            EnsurePreviewPin();

            if (bannerGO != null) bannerGO.SetActive(true);
            if (bannerTitleText != null) bannerTitleText.text = activeBannerTitle;
            if (bannerSubText != null) bannerSubText.text = defaultSubtext;
            if (bannerOutline != null) bannerOutline.effectColor = new Color(0.2f, 0.75f, 1f, 0.9f);

            if (previewPinTMP != null)
            {
                previewPinTMP.text = tagID.ToString();
                previewPinTMP.fontSize = tagID >= 10 ? 0.46f : 0.62f;
            }
            if (previewPinGO != null) previewPinGO.SetActive(false);

            Debug.Log($"[AnnotationPlacementController] Entered Sketchfab Placement Mode for Note #{tagID} (relocating={relocatingExisting}).");
        }

        public void CancelPlacement()
        {
            if (!isPlacing) return;

            isPlacing = false;
            isRelocatingExisting = false;
            pendingPlaceClick = false;
            isDraggingCamera = false;
            if (bannerGO != null) bannerGO.SetActive(false);
            if (previewPinGO != null) previewPinGO.SetActive(false);

            Debug.Log("[AnnotationPlacementController] Placement mode cancelled.");
            onCancelledCallback?.Invoke();
        }

        private void Update()
        {
            if (!isPlacing) return;

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null) return;
            }

            // Press Escape to cancel
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelPlacement();
                return;
            }

            // Handle warning timer decay
            if (warningTimer > 0f)
            {
                warningTimer -= Time.deltaTime;
                if (warningTimer <= 0f)
                {
                    if (bannerSubText != null) bannerSubText.text = defaultSubtext;
                    if (bannerOutline != null) bannerOutline.effectColor = new Color(0.2f, 0.75f, 1f, 0.9f);
                }
            }

            // Raycast strictly against character model surfaces
            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit = default;
            bool isOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool hitCharacter = !isOverUI && CharacterHitboxHelper.RaycastCharacter(ray, out hit);

            // Latch left-click vs camera-orbit drag so turning the camera never accidentally drops or cancels placement
            if (Input.GetMouseButtonDown(0) && !isOverUI)
            {
                pendingPlaceClick = true;
                isDraggingCamera = false;
                placeDownScreenPos = Input.mousePosition;
            }
            else if (pendingPlaceClick && Input.GetMouseButton(0))
            {
                if (Vector2.Distance((Vector2)Input.mousePosition, placeDownScreenPos) > MaxPlaceDragThresholdPx)
                {
                    isDraggingCamera = true;
                }
            }

            bool isOrbitingCamera = isDraggingCamera || Input.GetMouseButton(1) || Input.GetMouseButton(2);

            if (hitCharacter && !isOrbitingCamera)
            {
                // Surface hit on character model: update 3D preview pin directly on body surface
                if (previewPinGO != null)
                {
                    previewPinGO.SetActive(true);
                    previewPinGO.transform.position = hit.point;
                    previewPinGO.transform.rotation = mainCamera.transform.rotation;
                }

                if (warningTimer <= 0f && bannerSubText != null)
                {
                    string partName = hit.transform.name;
                    var cms = hit.collider.GetComponentInParent<CharacterModelSurface>();
                    if (cms != null && !string.IsNullOrEmpty(cms.bodyPartName)) partName = cms.bodyPartName;
                    string actionVerb = isRelocatingExisting ? "move" : "place";
                    bannerSubText.text = $"<color=#00E5FF>Target: {partName}</color> — Click to {actionVerb} Note #{placingTagID}";
                }
            }
            else
            {
                // Off character model (empty space / ground) or actively orbiting camera
                if (previewPinGO != null)
                {
                    previewPinGO.SetActive(false);
                }

                if (warningTimer <= 0f && bannerSubText != null)
                {
                    bannerSubText.text = defaultSubtext;
                }
            }

            // Commit placement only on a clean stationary Left Mouse Button release (not an orbit drag)
            if (Input.GetMouseButtonUp(0) && pendingPlaceClick)
            {
                bool wasCameraDrag = isDraggingCamera ||
                    Vector2.Distance((Vector2)Input.mousePosition, placeDownScreenPos) > MaxPlaceDragThresholdPx;
                pendingPlaceClick = false;
                isDraggingCamera = false;

                if (wasCameraDrag || isOverUI)
                {
                    return;
                }

                if (hitCharacter)
                {
                    // Strictly verify comment/description is present before placing a brand-new note!
                    if (!isRelocatingExisting && AnnotationManager.Instance != null && !AnnotationManager.Instance.HasValidComment())
                    {
                        CancelPlacement();
                        AnnotationManager.Instance.NotifyCommentRequired();
                        return;
                    }

                    // Placed successfully directly on the character model surface!
                    Vector3 surfacePoint = hit.point;
                    Transform hitBone = hit.transform;
                    LastPlacedBoneType = HumanBodyBones.LastBone;
                    LastPlacedBodyPartName = hit.transform != null ? hit.transform.name : "";

                    var hitSurface = hit.collider != null ? hit.collider.GetComponentInParent<CharacterModelSurface>() : null;
                    if (hitSurface != null)
                    {
                        LastPlacedBoneType = hitSurface.boneType;
                        if (!string.IsNullOrEmpty(hitSurface.bodyPartName))
                        {
                            LastPlacedBodyPartName = hitSurface.bodyPartName;
                        }
                        if (hitSurface.rootAnimator != null && hitSurface.boneType != HumanBodyBones.LastBone)
                        {
                            Transform mappedBone = hitSurface.rootAnimator.GetBoneTransform(hitSurface.boneType);
                            if (mappedBone != null) hitBone = mappedBone;
                        }
                    }
                    Vector3 surfaceNormal = hit.normal;

                    isPlacing = false;
                    isRelocatingExisting = false;
                    if (bannerGO != null) bannerGO.SetActive(false);
                    if (previewPinGO != null) previewPinGO.SetActive(false);

                    Debug.Log($"[AnnotationPlacementController] Successfully placed Note #{placingTagID} on character model at {surfacePoint} ({hitBone.name})");
                    onPlacedCallback?.Invoke(surfacePoint, hitBone, surfaceNormal);
                }
                else
                {
                    // Invalid click: user clicked outside the character model!
                    ShowOffModelWarning();
                }
            }
        }

        /// <summary>
        /// Shows an instructive warning banner at the top of the screen (e.g. when description is required).
        /// </summary>
        public void ShowWarningBanner(string title, string message, float duration = 3.0f)
        {
            EnsureBannerUI();
            if (bannerGO == null) return;

            if (warningBannerCoroutine != null)
            {
                StopCoroutine(warningBannerCoroutine);
            }
            warningBannerCoroutine = StartCoroutine(WarningBannerRoutine(title, message, duration));
        }

        private System.Collections.IEnumerator WarningBannerRoutine(string title, string message, float duration)
        {
            bannerGO.SetActive(true);
            if (bannerTitleText != null)
            {
                bannerTitleText.text = $"<color=#FF5252>[!] {title}</color>";
            }
            if (bannerSubText != null)
            {
                bannerSubText.text = message;
            }
            if (bannerOutline != null)
            {
                bannerOutline.effectColor = new Color(1f, 0.3f, 0.2f, 1f);
            }

            yield return new WaitForSeconds(duration);

            if (!isPlacing)
            {
                bannerGO.SetActive(false);
            }
            else
            {
                if (bannerTitleText != null)
                {
                    bannerTitleText.text = !string.IsNullOrEmpty(activeBannerTitle)
                        ? activeBannerTitle
                        : $"Click on the character model to place Note #{placingTagID}";
                }
                if (bannerSubText != null) bannerSubText.text = defaultSubtext;
                if (bannerOutline != null) bannerOutline.effectColor = new Color(0.2f, 0.75f, 1f, 0.9f);
            }
            warningBannerCoroutine = null;
        }

        private void ShowOffModelWarning()
        {
            warningTimer = 1.8f;
            if (bannerSubText != null)
            {
                bannerSubText.text = "<color=#FF5252>[!] Note must be on the character model! Click directly on the character.</color>";
            }
            if (bannerOutline != null)
            {
                bannerOutline.effectColor = new Color(1f, 0.3f, 0.2f, 1f); // Warning red outline
            }
        }

        private void EnsureBannerUI()
        {
            if (bannerGO != null) return;

            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            // Root Banner Container (Bigger and spacious: 680w x 78h)
            bannerGO = new GameObject("SketchfabPlacementBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            bannerGO.transform.SetParent(canvas.transform, false);

            RectTransform rect = bannerGO.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -24f);
            rect.sizeDelta = new Vector2(680f, 78f);
            bannerGO.transform.SetAsLastSibling(); // Ensure on top of all panels

            Image bg = bannerGO.GetComponent<Image>();
            bg.color = new Color(0.10f, 0.12f, 0.17f, 0.96f);
            bg.sprite = ModernUITheme.GetVectorCardSprite();
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1f;

            bannerOutline = bannerGO.GetComponent<Outline>();
            bannerOutline.effectColor = new Color(0.2f, 0.75f, 1f, 0.9f);
            bannerOutline.effectDistance = new Vector2(2f, -2f);

            // Horizontal layout
            GameObject rowGO = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGO.transform.SetParent(bannerGO.transform, false);
            RectTransform rowRect = rowGO.GetComponent<RectTransform>();
            rowRect.anchorMin = Vector2.zero; rowRect.anchorMax = Vector2.one;
            rowRect.offsetMin = new Vector2(20f, 8f); rowRect.offsetMax = new Vector2(-16f, -8f);

            HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Pin Icon (clean glyph, no broken square)
            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            iconGO.transform.SetParent(rowGO.transform, false);
            LayoutElement iconLE = iconGO.GetComponent<LayoutElement>();
            iconLE.preferredWidth = 28f;
            iconLE.flexibleWidth = 0f;
            TextMeshProUGUI iconTMP = iconGO.GetComponent<TextMeshProUGUI>();
            iconTMP.text = "<size=24><color=#00E5FF>◉</color></size>";
            iconTMP.alignment = TextAlignmentOptions.Center;

            // Text Column (Title + Subtext with generous flexible width)
            GameObject textColGO = new GameObject("TextCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            textColGO.transform.SetParent(rowGO.transform, false);
            LayoutElement textLE = textColGO.GetComponent<LayoutElement>();
            textLE.flexibleWidth = 1f;

            VerticalLayoutGroup vlg = textColGO.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 3f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject titleGO = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            titleGO.transform.SetParent(textColGO.transform, false);
            LayoutElement titleLE = titleGO.GetComponent<LayoutElement>();
            titleLE.minHeight = 26f;
            titleLE.flexibleHeight = 1f;
            bannerTitleText = titleGO.GetComponent<TextMeshProUGUI>();
            bannerTitleText.text = "Click on the character model to place Note #1";
            bannerTitleText.fontSize = 15f;
            bannerTitleText.fontStyle = FontStyles.Bold;
            bannerTitleText.color = Color.white;
            bannerTitleText.alignment = TextAlignmentOptions.MidlineLeft;

            GameObject subGO = new GameObject("Subtext", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            subGO.transform.SetParent(textColGO.transform, false);
            LayoutElement subLE = subGO.GetComponent<LayoutElement>();
            subLE.minHeight = 22f;
            subLE.flexibleHeight = 1f;
            bannerSubText = subGO.GetComponent<TextMeshProUGUI>();
            bannerSubText.text = defaultSubtext;
            bannerSubText.fontSize = 12f;
            bannerSubText.color = new Color(0.65f, 0.80f, 0.95f);
            bannerSubText.alignment = TextAlignmentOptions.MidlineLeft;

            // Cancel Button (spacious and clear)
            GameObject cancelBtnGO = new GameObject("CancelBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            cancelBtnGO.transform.SetParent(rowGO.transform, false);
            LayoutElement cancelLE = cancelBtnGO.GetComponent<LayoutElement>();
            cancelLE.preferredWidth = 120f;
            cancelLE.preferredHeight = 40f;
            cancelLE.flexibleWidth = 0f;
            Image cImg = cancelBtnGO.GetComponent<Image>();
            cImg.color = new Color(0.35f, 0.22f, 0.22f, 0.90f);
            cImg.sprite = ModernUITheme.GetVectorCardSprite();
            cImg.type = Image.Type.Sliced;
            cImg.pixelsPerUnitMultiplier = 1f;
            Button cBtn = cancelBtnGO.GetComponent<Button>();
            ColorBlock cb = cBtn.colors;
            cb.highlightedColor = new Color(0.85f, 0.25f, 0.25f, 1f);
            cb.pressedColor = new Color(0.65f, 0.15f, 0.15f, 1f);
            cBtn.colors = cb;
            cBtn.onClick.AddListener(CancelPlacement);

            GameObject cTextGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            cTextGO.transform.SetParent(cancelBtnGO.transform, false);
            RectTransform ctRect = cTextGO.GetComponent<RectTransform>();
            ctRect.anchorMin = Vector2.zero; ctRect.anchorMax = Vector2.one;
            ctRect.offsetMin = Vector2.zero; ctRect.offsetMax = Vector2.zero;
            TextMeshProUGUI cTMP = cTextGO.GetComponent<TextMeshProUGUI>();
            cTMP.text = "Cancel (Esc)";
            cTMP.fontSize = 12.5f;
            cTMP.fontStyle = FontStyles.Bold;
            cTMP.color = Color.white;
            cTMP.alignment = TextAlignmentOptions.Center;

            bannerGO.SetActive(false); // Initially hidden
        }

        private void EnsurePreviewPin()
        {
            if (previewPinGO != null) return;

            previewPinGO = new GameObject("PlacementPreviewPin");
            previewPinGO.transform.position = Vector3.zero;

            Shader unlitOverlayShader = Shader.Find("LeSoCo/AlwaysOnTopUnlit");
            if (unlitOverlayShader == null) unlitOverlayShader = Shader.Find("Sprites/Default");

            // 1. Preview Outer Rim (Flat disc at origin)
            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rim.transform.SetParent(previewPinGO.transform, false);
            rim.transform.localPosition = Vector3.zero;
            rim.transform.localScale = new Vector3(0.112f, 0.112f, 0.001f);
            Destroy(rim.GetComponent<Collider>());
            Renderer rimRend = rim.GetComponent<Renderer>();
            if (rimRend != null)
            {
                rimRend.material = new Material(unlitOverlayShader);
                rimRend.material.color = new Color(0.2f, 0.8f, 1f, 0.7f); // Glowing cyan rim preview
                rimRend.material.renderQueue = 4010;
                rimRend.sortingOrder = 0;
            }

            // 2. Preview Inner Sphere (Co-planar core at origin)
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.SetParent(previewPinGO.transform, false);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = new Vector3(0.100f, 0.100f, 0.001f);
            Destroy(sphere.GetComponent<Collider>()); // Don't block raycasts

            previewPinRenderer = sphere.GetComponent<Renderer>();
            if (previewPinRenderer != null)
            {
                previewPinRenderer.material = new Material(unlitOverlayShader);
                previewPinRenderer.material.color = new Color(0.18f, 0.18f, 0.20f, 0.95f);
                previewPinRenderer.material.renderQueue = 4011;
                previewPinRenderer.sortingOrder = 1;
            }

            // 3. Preview Number Text centered strictly at pin origin (zero parallax)
            GameObject textGO = new GameObject("Text");
            textGO.transform.SetParent(previewPinGO.transform, false);
            textGO.transform.localPosition = Vector3.zero;
            previewPinTMP = textGO.AddComponent<TextMeshPro>();
            previewPinTMP.text = "1";
            previewPinTMP.fontSize = 0.62f;
            previewPinTMP.fontStyle = FontStyles.Normal;
            previewPinTMP.outlineWidth = 0f;
            previewPinTMP.alignment = TextAlignmentOptions.Center;
            previewPinTMP.enableWordWrapping = false;
            previewPinTMP.overflowMode = TextOverflowModes.Overflow;
            previewPinTMP.color = Color.white;
            previewPinTMP.sortingOrder = 5;

            Shader tmpOverlay = Shader.Find("TextMeshPro/Distance Field Overlay");
            if (tmpOverlay == null) tmpOverlay = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay");
            if (tmpOverlay != null)
            {
                Material baseMat = previewPinTMP.font != null ? previewPinTMP.font.material : previewPinTMP.fontSharedMaterial;
                if (baseMat != null)
                {
                    Material m = new Material(baseMat);
                    m.shader = tmpOverlay;
                    m.renderQueue = 4015;
                    previewPinTMP.fontSharedMaterial = m;
                }
            }
            if (previewPinTMP.fontSharedMaterial != null)
            {
                previewPinTMP.fontSharedMaterial.renderQueue = 4015;
            }

            previewPinGO.SetActive(false);
        }
    }
}
