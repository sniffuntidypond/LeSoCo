using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using LeSoCo.Serialization;
using LeSoCo.UI;

public class AnnotationManager : MonoBehaviour
{
    private static AnnotationManager _instance;
    public static AnnotationManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<AnnotationManager>();
                if (_instance == null)
                {
                    var toolbox = FindFirstObjectByType<AnnotationToolboxPanel>();
                    if (toolbox != null)
                    {
                        _instance = toolbox.gameObject.AddComponent<AnnotationManager>();
                    }
                    else
                    {
                        GameObject go = new GameObject("AnnotationManager");
                        _instance = go.AddComponent<AnnotationManager>();
                    }
                }
            }
            return _instance;
        }
        set => _instance = value;
    }

    [Header("Dependencies")]
    public ReplayManager replayManager;
    public Camera mainCamera;
    public Transform drawingContainer; // Container for LineRenderers
    public AnnotationToolboxPanel toolboxPanel;

    [Header("Drawing Settings")]
    [Tooltip("Default line thickness (fallback)")]
    public float lineThickness = 0.005f;
    [Tooltip("Line thickness specifically for the pen tool (freehand drawing)")]
    public float penThickness = 0.005f;
    [Tooltip("Line thickness for shapes (Arrows, Circles, Rectangles, etc.)")]
    public float shapeThickness = 0.01f;
    [Tooltip("Fixed length for non-resizable arrow annotations")]
    public float fixedArrowLength = 0.20f;
    [Tooltip("Thickness scale multiplier for arrow annotations (smaller = thinner arrow, default 0.5)")]
    public float arrowThicknessScale = 0.5f;
    [Tooltip("Shaft width ratio relative to total arrowhead height (default 0.42 matching block arrow)")]
    public float arrowShaftWidthRatio = 0.42f;
    [Tooltip("Arrowhead length ratio relative to total arrow length (default 0.376 matching block arrow)")]
    public float arrowHeadLengthRatio = 0.376f;
    public Material lineMaterial;

    [Header("Cursor Settings")]
    [Tooltip("Custom cursor texture for pen tool. If null, automatically loads pen_cursor from Resources or Assets/UI Images.")]
    public Texture2D penCursorTexture;
    [Tooltip("Cursor hotspot offset in pixels from top-left. For 64x64 pen cursor, (3, 62) is the pen tip.")]
    public Vector2 penCursorHotspot = new Vector2(3f, 62f);
    [Tooltip("Custom cursor texture for eraser tool. If null, automatically loads eraser_cursor from Resources or Assets/UI Images.")]
    public Texture2D eraserCursorTexture;
    [Tooltip("Cursor hotspot offset in pixels from top-left. For 64x64 eraser cursor, (16, 61) is the contact point.")]
    public Vector2 eraserCursorHotspot = new Vector2(16f, 61f);
    [Tooltip("Custom cursor texture for arrow tool. If null, automatically loads arrow_cursor from Resources or Assets/UI Images.")]
    public Texture2D arrowCursorTexture;
    [Tooltip("Cursor hotspot offset in pixels from top-left. For 64x64 block arrow cursor, (59, 5) is the top-right arrow tip.")]
    public Vector2 arrowCursorHotspot = new Vector2(59f, 5f);
    [Tooltip("Custom cursor texture for circle tool. If null, automatically loads circle_cursor from Resources or Assets/UI Images.")]
    public Texture2D circleCursorTexture;
    [Tooltip("Cursor hotspot offset in pixels from top-left. For 64x64 circle cursor, (32, 32) is the center.")]
    public Vector2 circleCursorHotspot = new Vector2(32f, 32f);
    [Tooltip("Custom cursor texture for star tool. If null, automatically loads star_cursor from Resources or Assets/UI Images.")]
    public Texture2D starCursorTexture;
    [Tooltip("Cursor hotspot offset in pixels from top-left. For 64x64 star cursor, (32, 32) is the center.")]
    public Vector2 starCursorHotspot = new Vector2(32f, 32f);
    public CursorMode cursorMode = CursorMode.Auto;
    [Tooltip("Whether to revert to default OS arrow when hovering over UI panels while pen, eraser, arrow, circle, or star tool is active.")]
    public bool showDefaultCursorOverUI = false;
    
    private AnnotationElementType currentTool = AnnotationElementType.Freehand;
    private Color currentColor = new Color(0.835f, 0.368f, 0f); // Vermilion (first color in palette)
    private readonly Dictionary<Color32, Texture2D> _tintedPenCursorCache = new Dictionary<Color32, Texture2D>();
    private readonly Dictionary<Color32, Texture2D> _tintedArrowCursorCache = new Dictionary<Color32, Texture2D>();
    private readonly Dictionary<Color32, Texture2D> _tintedCircleCursorCache = new Dictionary<Color32, Texture2D>();
    private readonly Dictionary<Color32, Texture2D> _tintedStarCursorCache = new Dictionary<Color32, Texture2D>();

    private List<AnnotationElement> currentElements = new List<AnnotationElement>();
    private LineRenderer currentLineRenderer;
    private AnnotationElement currentElement;

    private bool isDrawing = false;
    private bool isPenActive = false;
    private bool isEraserActive = false;
    private bool isArrowActive = false;
    private bool isCircleActive = false;
    private bool isStarActive = false;
    private bool isDrawingEnabled = false;
    public bool IsAnyDrawingToolActive => isDrawingEnabled || isPenActive || isEraserActive || isArrowActive || isCircleActive || isStarActive;
    public bool IsPlacementActive => placementController != null && placementController.isPlacing;
    public SpatialAnnotation EditingAnnotation { get; private set; }
    public Annotation3DMarker EditingMarker { get; private set; }
    public bool IsEditingAnnotation => EditingAnnotation != null;
    public bool IsEditingCameraView { get; private set; }
    private bool isSyncingInputs = false;
    private bool isMovingExistingPin = false;
    public bool IsMovingExistingPin => isMovingExistingPin;

    /// <summary>
    /// Checks whether the user is actively adding a new annotation (placing a pin on the character model,
    /// drafting comments/titles in the toolbox, or using drawing/telestrator tools).
    /// </summary>
    public bool IsAddingAnnotation
    {
        get
        {
            // 1. Actively in Sketchfab placement mode for a new note pin
            if (IsPlacementActive && !isMovingExistingPin) return true;

            // 2. Drafting title or comment for a new annotation in the toolbox
            if (!IsEditingAnnotation)
            {
                if (toolboxPanel == null)
                {
                    toolboxPanel = GetComponent<AnnotationToolboxPanel>();
                    if (toolboxPanel == null) toolboxPanel = FindFirstObjectByType<AnnotationToolboxPanel>();
                }
                if (toolboxPanel != null)
                {
                    if (toolboxPanel.commentInput != null && (!string.IsNullOrWhiteSpace(toolboxPanel.commentInput.text) || toolboxPanel.commentInput.isFocused))
                        return true;
                    if (toolboxPanel.titleInput != null && (!string.IsNullOrWhiteSpace(toolboxPanel.titleInput.text) || toolboxPanel.titleInput.isFocused))
                    {
                        string t = toolboxPanel.titleInput.text.Trim();
                        if (!string.IsNullOrEmpty(t) && !t.Equals("Suffix...", System.StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                }

                // 3. Actively drawing or pending telestrator elements on the canvas for a new note
                if (IsAnyDrawingToolActive || (currentElements != null && currentElements.Count > 0))
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Checks whether the user is actively editing an existing annotation
    /// (modifying note content, editing camera view, relocating pin, or inline editing on a note card).
    /// </summary>
    public bool IsEditingAnyAnnotation
    {
        get
        {
            if (IsEditingAnnotation) return true;
            if (IsEditingCameraView) return true;
            if (isMovingExistingPin) return true;
            if (EditingMarker != null && EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline) return true;

            // Also check if any active note card in the scene is currently editing inline
            var noteCards = FindObjectsByType<AnnotationNoteCard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var card in noteCards)
            {
                if (card != null && card.IsEditingInline) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Returns true if the user is either adding a new annotation or editing an existing annotation.
    /// Provides an informative error message explaining why scene resetting is blocked to prevent overwriting.
    /// </summary>
    public bool IsAddingOrEditingAnnotation(out string errorReason)
    {
        if (IsEditingCameraView)
        {
            int tag = EditingAnnotation != null ? EditingAnnotation.tagID : 0;
            errorReason = tag > 0
                ? $"Cannot reset scene while editing camera view for Note #{tag} to prevent overwriting the current scene. Please save or cancel the view edit first."
                : "Cannot reset scene while editing an annotation's camera view to prevent overwriting the current scene. Please save or cancel the view edit first.";
            return true;
        }

        if (isMovingExistingPin)
        {
            int tag = EditingAnnotation != null ? EditingAnnotation.tagID : 0;
            errorReason = tag > 0
                ? $"Cannot reset scene while relocating the pin for Note #{tag} to prevent overwriting the current scene. Please place the pin or cancel first."
                : "Cannot reset scene while relocating an annotation pin to prevent overwriting the current scene. Please place the pin or cancel first.";
            return true;
        }

        if (IsEditingAnnotation)
        {
            int tag = EditingAnnotation.tagID;
            errorReason = $"Cannot reset scene while editing Note #{tag} to prevent overwriting the current scene. Please save or cancel changes first.";
            return true;
        }

        if (EditingMarker != null && EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline)
        {
            int tag = EditingMarker.annotationData != null ? EditingMarker.annotationData.tagID : 0;
            errorReason = tag > 0
                ? $"Cannot reset scene while editing Note #{tag} to prevent overwriting the current scene. Please save or cancel changes first."
                : "Cannot reset scene while editing an annotation to prevent overwriting the current scene. Please save or cancel changes first.";
            return true;
        }

        var activeCards = FindObjectsByType<AnnotationNoteCard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var card in activeCards)
        {
            if (card != null && card.IsEditingInline)
            {
                int tag = card.annotationData != null ? card.annotationData.tagID : 0;
                errorReason = tag > 0
                    ? $"Cannot reset scene while editing Note #{tag} to prevent overwriting the current scene. Please save or cancel changes first."
                    : "Cannot reset scene while editing an annotation to prevent overwriting the current scene. Please save or cancel changes first.";
                return true;
            }
        }

        if (IsPlacementActive && !isMovingExistingPin)
        {
            errorReason = "Cannot reset scene while placing a new annotation pin on the character model to prevent overwriting the current scene. Please place the note pin or press Cancel / Escape first.";
            return true;
        }

        if (IsAddingAnnotation)
        {
            errorReason = "Cannot reset scene while drafting a new annotation to prevent overwriting the current scene. Please save or clear the annotation first.";
            return true;
        }

        errorReason = string.Empty;
        return false;
    }

    /// <summary>
    /// Returns true if the user is either adding a new annotation or editing an existing annotation.
    /// </summary>
    public bool IsAddingOrEditingAnnotation()
    {
        return IsAddingOrEditingAnnotation(out _);
    }
    private bool pendingSnapshotCustomView = false;
    private bool wasCardOpenBeforeCamEdit = false;
    private bool wasInlineEditingBeforeCamEdit = false;
    private Vector2 emptyClickDownPos;
    private bool pendingEmptyClickClearDrawing = false;
    private GameObject cameraEditBannerGO;
    private TextMeshProUGUI cameraEditTitleText;
    private TextMeshProUGUI cameraEditSubText;
    private bool isCursorOverUI = false;
    private Vector3 drawStartPoint;
    private LeSoCo.UI.AnnotationPlacementController placementController;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureRuntimeInstance()
    {
        if (FindFirstObjectByType<AnnotationToolboxPanel>() != null)
        {
            _ = Instance;
        }
    }

    private void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>();

        if (drawingContainer == null)
        {
            drawingContainer = new GameObject("DrawingContainer").transform;
        }

        // Default Material
        if (lineMaterial == null)
        {
            Shader overlayShader = Shader.Find("LeSoCo/AlwaysOnTopUnlit");
            lineMaterial = new Material(overlayShader != null ? overlayShader : Shader.Find("Sprites/Default"));
            lineMaterial.color = Color.white;
        }

        // Preload cursors
        GetPenCursorTexture();
        GetEraserCursorTexture();
        GetArrowCursorTexture();
        GetCircleCursorTexture();
        GetStarCursorTexture();

        SetupToolboxListeners();
        EnsureScreenCanvasScaling();
        LeSoCo.UI.CharacterHitboxHelper.EnsureCharacterColliders();
    }

    private void OnDisable()
    {
        ResetCursor();
    }

    private void OnDestroy()
    {
        ResetCursor();
        foreach (var tex in _tintedPenCursorCache.Values)
        {
            if (tex != null) Destroy(tex);
        }
        _tintedPenCursorCache.Clear();

        foreach (var tex in _tintedArrowCursorCache.Values)
        {
            if (tex != null) Destroy(tex);
        }
        _tintedArrowCursorCache.Clear();

        foreach (var tex in _tintedCircleCursorCache.Values)
        {
            if (tex != null) Destroy(tex);
        }
        _tintedCircleCursorCache.Clear();

        foreach (var tex in _tintedStarCursorCache.Values)
        {
            if (tex != null) Destroy(tex);
        }
        _tintedStarCursorCache.Clear();
    }

    public void SetupToolboxListeners()
    {
        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>();
            if (toolboxPanel == null)
            {
                toolboxPanel = FindFirstObjectByType<AnnotationToolboxPanel>();
            }
        }

        if (toolboxPanel != null)
        {
            if (toolboxPanel.penButton != null)
            {
                toolboxPanel.penButton.onClick.RemoveListener(OnPenButtonClicked);
                toolboxPanel.penButton.onClick.AddListener(OnPenButtonClicked);
            }

            if (toolboxPanel.eraserButton != null)
            {
                toolboxPanel.eraserButton.onClick.RemoveListener(OnEraserButtonClicked);
                toolboxPanel.eraserButton.onClick.AddListener(OnEraserButtonClicked);
            }

            if (toolboxPanel.arrowButton != null)
            {
                toolboxPanel.arrowButton.onClick.RemoveListener(OnArrowButtonClicked);
                toolboxPanel.arrowButton.onClick.AddListener(OnArrowButtonClicked);
            }
            if (toolboxPanel.lineButton != null)
            {
                toolboxPanel.lineButton.onClick.RemoveListener(OnArrowButtonClicked);
                toolboxPanel.lineButton.onClick.AddListener(OnArrowButtonClicked);
            }
            if (toolboxPanel.starButton != null)
            {
                toolboxPanel.starButton.onClick.RemoveListener(OnStarButtonClicked);
                toolboxPanel.starButton.onClick.AddListener(OnStarButtonClicked);
            }
            if (toolboxPanel.circleButton != null)
            {
                toolboxPanel.circleButton.onClick.RemoveListener(OnCircleButtonClicked);
                toolboxPanel.circleButton.onClick.AddListener(OnCircleButtonClicked);
            }
            if (toolboxPanel.rectangleButton != null)
            {
                toolboxPanel.rectangleButton.onClick.AddListener(() => SelectTool(AnnotationElementType.Rectangle));
            }

            if (toolboxPanel.redColorButton != null)
            {
                toolboxPanel.redColorButton.onClick.RemoveAllListeners();
                toolboxPanel.redColorButton.onClick.AddListener(() => SetColor(new Color(0.835f, 0.368f, 0f))); // Vermilion
            }
            if (toolboxPanel.blueColorButton != null)
            {
                toolboxPanel.blueColorButton.onClick.RemoveAllListeners();
                toolboxPanel.blueColorButton.onClick.AddListener(() => SetColor(new Color(0.337f, 0.705f, 0.913f))); // Sky Blue
            }
            if (toolboxPanel.greenColorButton != null)
            {
                toolboxPanel.greenColorButton.onClick.RemoveAllListeners();
                toolboxPanel.greenColorButton.onClick.AddListener(() => SetColor(new Color(0f, 0.619f, 0.45f))); // Bluish Green
            }
            if (toolboxPanel.yellowColorButton != null)
            {
                toolboxPanel.yellowColorButton.onClick.RemoveAllListeners();
                toolboxPanel.yellowColorButton.onClick.AddListener(() => SetColor(new Color(0.941f, 0.894f, 0.258f))); // Yellow
            }
            if (toolboxPanel.orangeColorButton != null)
            {
                toolboxPanel.orangeColorButton.onClick.RemoveAllListeners();
                toolboxPanel.orangeColorButton.onClick.AddListener(() => SetColor(new Color(0.901f, 0.623f, 0f))); // Orange
            }

            UpdateColorButtonSelection(currentColor);

            toolboxPanel.EnsureEditControlsBuilt();

            if (toolboxPanel.saveButton != null)
            {
                toolboxPanel.saveButton.onClick.RemoveListener(OnSaveButtonClicked);
                toolboxPanel.saveButton.onClick.AddListener(OnSaveButtonClicked);
            }
            if (toolboxPanel.snapshotButton != null)
            {
                toolboxPanel.snapshotButton.onClick.RemoveListener(OnSaveButtonClicked);
                toolboxPanel.snapshotButton.onClick.RemoveListener(OnSnapshotButtonClicked);
                toolboxPanel.snapshotButton.onClick.AddListener(OnSnapshotButtonClicked);
            }
            if (toolboxPanel.movePinButton != null)
            {
                toolboxPanel.movePinButton.onClick.RemoveListener(StartMovingEditedAnnotationPin);
                toolboxPanel.movePinButton.onClick.AddListener(StartMovingEditedAnnotationPin);
            }
            if (toolboxPanel.deleteButton != null)
            {
                toolboxPanel.deleteButton.onClick.RemoveListener(OnDeleteActiveAnnotationClicked);
                toolboxPanel.deleteButton.onClick.AddListener(OnDeleteActiveAnnotationClicked);
            }
            if (toolboxPanel.cancelEditButton != null)
            {
                toolboxPanel.cancelEditButton.onClick.RemoveListener(OnCancelEditButtonClicked);
                toolboxPanel.cancelEditButton.onClick.AddListener(OnCancelEditButtonClicked);
            }
            if (toolboxPanel.clearButton != null)
            {
                toolboxPanel.clearButton.onClick.RemoveListener(OnClearButtonClicked);
                toolboxPanel.clearButton.onClick.AddListener(OnClearButtonClicked);
            }

            if (toolboxPanel.commentInput != null)
            {
                toolboxPanel.commentInput.onValueChanged.RemoveListener(OnToolboxCommentChanged);
                toolboxPanel.commentInput.onValueChanged.AddListener(OnToolboxCommentChanged);
            }

            if (toolboxPanel.titleInput != null)
            {
                toolboxPanel.titleInput.onValueChanged.RemoveListener(OnToolboxTitleChanged);
                toolboxPanel.titleInput.onValueChanged.AddListener(OnToolboxTitleChanged);
            }

            ResetToolboxInputs();
        }
    }

    private void OnSaveButtonClicked()
    {
        if (IsEditingCameraView)
        {
            ConfirmCameraViewEdit();
        }
        pendingSnapshotCustomView = false;
        SaveAnnotation();
        SetPenActive(false);
        SetEraserActive(false);
        SetArrowActive(false);
        SetCircleActive(false);
        SetStarActive(false);
    }

    private void OnSnapshotButtonClicked()
    {
        if (IsEditingCameraView)
        {
            ConfirmCameraViewEdit();
        }
        else if (IsEditingAnnotation)
        {
            BeginCameraViewEdit(EditingAnnotation, EditingMarker);
        }
        else
        {
            pendingSnapshotCustomView = true;
            SaveAnnotation();
            SetPenActive(false);
            SetEraserActive(false);
            SetArrowActive(false);
            SetCircleActive(false);
            SetStarActive(false);
        }
    }

    private void OnCancelEditButtonClicked()
    {
        if (IsEditingCameraView)
        {
            CancelCameraViewEdit(restoreSavedCamera: true);
        }
        else
        {
            CancelEditingAnnotation(closeMarkerNote: true);
        }
    }

    private void OnDeleteActiveAnnotationClicked()
    {
        if (EditingAnnotation != null)
        {
            DeleteAnnotation(EditingAnnotation);
        }
    }

    private void OnClearButtonClicked()
    {
        ClearDrawing();
        if (!IsEditingAnnotation)
        {
            ResetToolboxInputs();
        }
        SetPenActive(false);
        SetEraserActive(false);
        SetArrowActive(false);
        SetCircleActive(false);
        SetStarActive(false);
    }

    public void OnPenButtonClicked()
    {
        // Deactivate eraser, arrow, circle, and star if active
        if (isEraserActive) SetEraserActive(false);
        if (isArrowActive) SetArrowActive(false);
        if (isCircleActive) SetCircleActive(false);
        if (isStarActive) SetStarActive(false);

        // Toggle pen tool on/off
        if (isPenActive)
        {
            SetPenActive(false);
        }
        else
        {
            SetPenActive(true);
        }
    }

    public void OnEraserButtonClicked()
    {
        // Deactivate pen, arrow, circle, and star if active
        if (isPenActive) SetPenActive(false);
        if (isArrowActive) SetArrowActive(false);
        if (isCircleActive) SetCircleActive(false);
        if (isStarActive) SetStarActive(false);

        // Toggle eraser tool on/off
        if (isEraserActive)
        {
            SetEraserActive(false);
        }
        else
        {
            SetEraserActive(true);
        }
    }

    public void OnArrowButtonClicked()
    {
        // Deactivate pen, eraser, circle, and star if active
        if (isPenActive) SetPenActive(false);
        if (isEraserActive) SetEraserActive(false);
        if (isCircleActive) SetCircleActive(false);
        if (isStarActive) SetStarActive(false);

        // Toggle arrow tool on/off
        if (isArrowActive)
        {
            SetArrowActive(false);
        }
        else
        {
            SetArrowActive(true);
        }
    }

    public void OnCircleButtonClicked()
    {
        // Deactivate pen, eraser, arrow, and star if active
        if (isPenActive) SetPenActive(false);
        if (isEraserActive) SetEraserActive(false);
        if (isArrowActive) SetArrowActive(false);
        if (isStarActive) SetStarActive(false);

        // Toggle circle tool on/off
        if (isCircleActive)
        {
            SetCircleActive(false);
        }
        else
        {
            SetCircleActive(true);
        }
    }

    public void OnStarButtonClicked()
    {
        // Deactivate pen, eraser, arrow, and circle if active
        if (isPenActive) SetPenActive(false);
        if (isEraserActive) SetEraserActive(false);
        if (isArrowActive) SetArrowActive(false);
        if (isCircleActive) SetCircleActive(false);

        // Toggle star tool on/off
        if (isStarActive)
        {
            SetStarActive(false);
        }
        else
        {
            SetStarActive(true);
        }
    }

    public void SetPenActive(bool active)
    {
        if (active && IsEditingCameraView) ExitCameraViewEditKeepCurrentCamera();
        isPenActive = active;
        isDrawingEnabled = active;

        if (active)
        {
            currentTool = AnnotationElementType.Freehand;
            ApplyPenCursor();
            HighlightPenButton(true);
            Debug.Log("[AnnotationManager] Pen tool activated. Cursor changed to pen icon.");
        }
        else
        {
            ResetCursor();
            HighlightPenButton(false);
            Debug.Log("[AnnotationManager] Pen tool deactivated. Cursor restored.");
        }
    }

    public void SetEraserActive(bool active)
    {
        if (active && IsEditingCameraView) ExitCameraViewEditKeepCurrentCamera();
        isEraserActive = active;

        if (active)
        {
            ApplyEraserCursor();
            HighlightEraserButton(true);
            Debug.Log("[AnnotationManager] Eraser tool activated. Cursor changed to eraser icon.");
        }
        else
        {
            ResetCursor();
            HighlightEraserButton(false);
            Debug.Log("[AnnotationManager] Eraser tool deactivated. Cursor restored.");
        }
    }

    public void SetArrowActive(bool active)
    {
        if (active && IsEditingCameraView) ExitCameraViewEditKeepCurrentCamera();
        isArrowActive = active;
        isDrawingEnabled = active;

        if (active)
        {
            currentTool = AnnotationElementType.LineArrow;
            ApplyArrowCursor();
            HighlightArrowButton(true);
            Debug.Log("[AnnotationManager] Arrow tool activated. Cursor changed to arrow icon.");
        }
        else
        {
            ResetCursor();
            HighlightArrowButton(false);
            Debug.Log("[AnnotationManager] Arrow tool deactivated. Cursor restored.");
        }
    }

    public void SetCircleActive(bool active)
    {
        if (active && IsEditingCameraView) ExitCameraViewEditKeepCurrentCamera();
        isCircleActive = active;
        isDrawingEnabled = active;

        if (active)
        {
            currentTool = AnnotationElementType.Circle;
            ApplyCircleCursor();
            HighlightCircleButton(true);
            Debug.Log("[AnnotationManager] Circle tool activated. Cursor changed to circle icon.");
        }
        else
        {
            ResetCursor();
            HighlightCircleButton(false);
            Debug.Log("[AnnotationManager] Circle tool deactivated. Cursor restored.");
        }
    }

    public void SetStarActive(bool active)
    {
        if (active && IsEditingCameraView) ExitCameraViewEditKeepCurrentCamera();
        isStarActive = active;
        isDrawingEnabled = active;

        if (active)
        {
            currentTool = AnnotationElementType.Star;
            ApplyStarCursor();
            HighlightStarButton(true);
            Debug.Log("[AnnotationManager] Star tool activated. Cursor changed to star icon.");
        }
        else
        {
            ResetCursor();
            HighlightStarButton(false);
            Debug.Log("[AnnotationManager] Star tool deactivated. Cursor restored.");
        }
    }

    public void SelectTool(AnnotationElementType tool)
    {
        currentTool = tool;
        isDrawingEnabled = true;

        if (isEraserActive)
        {
            SetEraserActive(false);
        }

        if (tool == AnnotationElementType.Freehand)
        {
            if (isArrowActive) SetArrowActive(false);
            if (isCircleActive) SetCircleActive(false);
            if (isStarActive) SetStarActive(false);
            SetPenActive(true);
        }
        else if (tool == AnnotationElementType.LineArrow)
        {
            if (isPenActive) SetPenActive(false);
            if (isCircleActive) SetCircleActive(false);
            if (isStarActive) SetStarActive(false);
            SetArrowActive(true);
        }
        else if (tool == AnnotationElementType.Circle)
        {
            if (isPenActive) SetPenActive(false);
            if (isArrowActive) SetArrowActive(false);
            if (isStarActive) SetStarActive(false);
            SetCircleActive(true);
        }
        else if (tool == AnnotationElementType.Star)
        {
            if (isPenActive) SetPenActive(false);
            if (isArrowActive) SetArrowActive(false);
            if (isCircleActive) SetCircleActive(false);
            SetStarActive(true);
        }
        else
        {
            isPenActive = false;
            isArrowActive = false;
            isCircleActive = false;
            isStarActive = false;
            ResetCursor();
            HighlightPenButton(false);
            HighlightArrowButton(false);
            HighlightCircleButton(false);
            HighlightStarButton(false);
            Debug.Log($"[AnnotationManager] Tool set to {tool}. Cursor restored.");
        }
    }

    public void SetTool(AnnotationElementType tool)
    {
        SelectTool(tool);
    }

    public void ApplyPenCursor()
    {
        Texture2D tex = GetTintedPenCursor(currentColor);
        if (tex != null)
        {
            Cursor.SetCursor(tex, penCursorHotspot, cursorMode);
        }
        else
        {
            Debug.LogWarning("[AnnotationManager] Pen cursor texture not found!");
        }
    }

    public void ApplyEraserCursor()
    {
        Texture2D tex = GetEraserCursorTexture();
        if (tex != null)
        {
            Cursor.SetCursor(tex, eraserCursorHotspot, cursorMode);
        }
        else
        {
            Debug.LogWarning("[AnnotationManager] Eraser cursor texture not found!");
        }
    }

    public void ApplyArrowCursor()
    {
        Texture2D tex = GetTintedArrowCursor(currentColor);
        if (tex != null)
        {
            Cursor.SetCursor(tex, arrowCursorHotspot, cursorMode);
        }
        else
        {
            Debug.LogWarning("[AnnotationManager] Arrow cursor texture not found!");
        }
    }

    public void ApplyCircleCursor()
    {
        Texture2D tex = GetTintedCircleCursor(currentColor);
        if (tex != null)
        {
            Cursor.SetCursor(tex, circleCursorHotspot, cursorMode);
        }
        else
        {
            Debug.LogWarning("[AnnotationManager] Circle cursor texture not found!");
        }
    }

    public void ApplyStarCursor()
    {
        Texture2D tex = GetTintedStarCursor(currentColor);
        if (tex != null)
        {
            Cursor.SetCursor(tex, starCursorHotspot, cursorMode);
        }
        else
        {
            Debug.LogWarning("[AnnotationManager] Star cursor texture not found!");
        }
    }

    public void ResetCursor()
    {
        Cursor.SetCursor(null, Vector2.zero, cursorMode);
    }

    public Texture2D GetTintedPenCursor(Color color)
    {
        return GetTintedCursor(GetPenCursorTexture(), color, _tintedPenCursorCache, "PenCursor");
    }

    public Texture2D GetTintedArrowCursor(Color color)
    {
        return GetTintedCursor(GetArrowCursorTexture(), color, _tintedArrowCursorCache, "ArrowCursor");
    }

    public Texture2D GetTintedCircleCursor(Color color)
    {
        return GetTintedCursor(GetCircleCursorTexture(), color, _tintedCircleCursorCache, "CircleCursor");
    }

    public Texture2D GetTintedStarCursor(Color color)
    {
        return GetTintedCursor(GetStarCursorTexture(), color, _tintedStarCursorCache, "StarCursor");
    }

    private Texture2D GetTintedCursor(Texture2D baseTex, Color color, Dictionary<Color32, Texture2D> cache, string prefix)
    {
        Color32 col32 = color;
        if (cache.TryGetValue(col32, out Texture2D cached) && cached != null)
        {
            return cached;
        }

        if (baseTex == null) return null;

        Texture2D readableBase = baseTex;
        bool createdReadableCopy = false;

        if (!baseTex.isReadable)
        {
            RenderTexture rt = RenderTexture.GetTemporary(baseTex.width, baseTex.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(baseTex, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            readableBase = new Texture2D(baseTex.width, baseTex.height, TextureFormat.RGBA32, false);
            readableBase.ReadPixels(new Rect(0, 0, baseTex.width, baseTex.height), 0, 0);
            readableBase.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            createdReadableCopy = true;
        }

        Color[] basePixels = readableBase.GetPixels();
        Color[] tintedPixels = new Color[basePixels.Length];

        for (int i = 0; i < basePixels.Length; i++)
        {
            Color p = basePixels[i];
            if (p.a < 0.05f)
            {
                tintedPixels[i] = Color.clear;
            }
            // Tint the white icon lines/body with selected color
            else if (p.r > 0.5f && p.g > 0.5f && p.b > 0.5f)
            {
                tintedPixels[i] = new Color(color.r * p.r, color.g * p.g, color.b * p.b, p.a);
            }
            else
            {
                // Dark outline stays dark for high contrast
                tintedPixels[i] = p;
            }
        }

        Texture2D tintedTex = new Texture2D(baseTex.width, baseTex.height, TextureFormat.RGBA32, false);
        tintedTex.name = $"{prefix}_{ColorUtility.ToHtmlStringRGBA(col32)}";
        tintedTex.filterMode = FilterMode.Bilinear;
        tintedTex.SetPixels(tintedPixels);
        tintedTex.Apply();

        if (createdReadableCopy)
        {
            Destroy(readableBase);
        }

        cache[col32] = tintedTex;
        return tintedTex;
    }

    public Texture2D GetPenCursorTexture()
    {
        if (penCursorTexture != null) return penCursorTexture;

        // Try Resources folder first
        penCursorTexture = Resources.Load<Texture2D>("pen_cursor");
        if (penCursorTexture != null) return penCursorTexture;

#if UNITY_EDITOR
        // Fallback to AssetDatabase
        penCursorTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/pen_cursor.png");
        if (penCursorTexture != null) return penCursorTexture;
#endif

        return null;
    }

    public Texture2D GetEraserCursorTexture()
    {
        if (eraserCursorTexture != null) return eraserCursorTexture;

        // Try Resources folder first
        eraserCursorTexture = Resources.Load<Texture2D>("eraser_cursor");
        if (eraserCursorTexture != null) return eraserCursorTexture;

#if UNITY_EDITOR
        // Fallback to AssetDatabase
        eraserCursorTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/eraser_cursor.png");
        if (eraserCursorTexture != null) return eraserCursorTexture;
#endif

        return null;
    }

    public Texture2D GetArrowCursorTexture()
    {
        if (arrowCursorTexture != null) return arrowCursorTexture;

        // Try Resources folder first
        arrowCursorTexture = Resources.Load<Texture2D>("arrow_cursor");
        if (arrowCursorTexture != null) return arrowCursorTexture;

#if UNITY_EDITOR
        // Fallback to AssetDatabase
        arrowCursorTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/arrow_cursor.png");
        if (arrowCursorTexture != null) return arrowCursorTexture;
#endif

        return null;
    }

    public Texture2D GetCircleCursorTexture()
    {
        if (circleCursorTexture != null) return circleCursorTexture;

        if (toolboxPanel != null && toolboxPanel.circleCursorTexture != null)
        {
            circleCursorTexture = toolboxPanel.circleCursorTexture;
            return circleCursorTexture;
        }

        // Try Resources folder first
        circleCursorTexture = Resources.Load<Texture2D>("circle_cursor");
        if (circleCursorTexture != null) return circleCursorTexture;

#if UNITY_EDITOR
        // Fallback to AssetDatabase
        circleCursorTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/circle_cursor.png");
        if (circleCursorTexture != null) return circleCursorTexture;
#endif

        return null;
    }

    public Texture2D GetStarCursorTexture()
    {
        if (starCursorTexture != null) return starCursorTexture;

        if (toolboxPanel != null && toolboxPanel.starCursorTexture != null)
        {
            starCursorTexture = toolboxPanel.starCursorTexture;
            return starCursorTexture;
        }

        // Try Resources folder first
        starCursorTexture = Resources.Load<Texture2D>("star_cursor");
        if (starCursorTexture != null) return starCursorTexture;

#if UNITY_EDITOR
        // Fallback to AssetDatabase
        starCursorTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/star_cursor.png");
        if (starCursorTexture != null) return starCursorTexture;
#endif

        return null;
    }

    private void HighlightPenButton(bool highlight)
    {
        if (toolboxPanel == null || toolboxPanel.penButton == null) return;
        Image img = toolboxPanel.penButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = highlight ? new Color(0.2f, 0.6f, 0.9f, 0.45f) : Color.clear;
        }
    }

    private void HighlightEraserButton(bool highlight)
    {
        if (toolboxPanel == null || toolboxPanel.eraserButton == null) return;
        Image img = toolboxPanel.eraserButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = highlight ? new Color(0.2f, 0.6f, 0.9f, 0.45f) : Color.clear;
        }
    }

    private void HighlightArrowButton(bool highlight)
    {
        if (toolboxPanel == null || toolboxPanel.arrowButton == null) return;
        Image img = toolboxPanel.arrowButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = highlight ? new Color(0.2f, 0.6f, 0.9f, 0.45f) : Color.clear;
        }
    }

    private void HighlightCircleButton(bool highlight)
    {
        if (toolboxPanel == null || toolboxPanel.circleButton == null) return;
        Image img = toolboxPanel.circleButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = highlight ? new Color(0.2f, 0.6f, 0.9f, 0.45f) : Color.clear;
        }
    }

    private void HighlightStarButton(bool highlight)
    {
        if (toolboxPanel == null || toolboxPanel.starButton == null) return;
        Image img = toolboxPanel.starButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = highlight ? new Color(0.2f, 0.6f, 0.9f, 0.45f) : Color.clear;
        }
    }

    public void SetColor(Color color)
    {
        currentColor = color;
        Debug.Log($"[AnnotationManager] Color set to {color}");
        UpdateColorButtonSelection(color);

        if (isEraserActive)
        {
            SetEraserActive(false);
            SetPenActive(true);
        }
        else if (isPenActive)
        {
            ApplyPenCursor();
        }
        else if (isArrowActive)
        {
            ApplyArrowCursor();
        }
        else if (isCircleActive)
        {
            ApplyCircleCursor();
        }
        else if (isStarActive)
        {
            ApplyStarCursor();
        }
        else
        {
            SetPenActive(true);
        }
    }

    public void UpdateColorButtonSelection(Color selectedColor)
    {
        if (toolboxPanel == null) return;

        SetColorButtonVisual(toolboxPanel.redColorButton, new Color(0.835f, 0.368f, 0f), selectedColor);
        SetColorButtonVisual(toolboxPanel.blueColorButton, new Color(0.337f, 0.705f, 0.913f), selectedColor);
        SetColorButtonVisual(toolboxPanel.greenColorButton, new Color(0f, 0.619f, 0.45f), selectedColor);
        SetColorButtonVisual(toolboxPanel.yellowColorButton, new Color(0.941f, 0.894f, 0.258f), selectedColor);
        SetColorButtonVisual(toolboxPanel.orangeColorButton, new Color(0.901f, 0.623f, 0f), selectedColor);
    }

    private void SetColorButtonVisual(Button btn, Color btnColor, Color selectedColor)
    {
        if (btn == null) return;

        bool isSelected = (Mathf.Abs(btnColor.r - selectedColor.r) < 0.05f &&
                           Mathf.Abs(btnColor.g - selectedColor.g) < 0.05f &&
                           Mathf.Abs(btnColor.b - selectedColor.b) < 0.05f);

        Outline outline = btn.GetComponent<Outline>();
        if (outline == null)
        {
            outline = btn.gameObject.AddComponent<Outline>();
        }

        if (outline != null)
        {
            outline.effectColor = isSelected ? Color.white : new Color(0f, 0f, 0f, 0.35f);
            outline.effectDistance = isSelected ? new Vector2(3f, -3f) : new Vector2(1f, -1f);
            outline.enabled = true;
        }

        btn.transform.localScale = isSelected ? new Vector3(1.12f, 1.12f, 1f) : Vector3.one;
    }

    private void EraseAtMousePosition()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        Vector2 mouseScreen = Input.mousePosition;
        float eraseRadiusScreen = 30f; // Screen pixel radius for eraser hit

        for (int i = currentElements.Count - 1; i >= 0; i--)
        {
            var el = currentElements[i];
            bool hit = false;
            foreach (var pt in el.points)
            {
                Vector3 screenPt = mainCamera.WorldToScreenPoint(pt.position);
                if (screenPt.z > 0 && Vector2.Distance(new Vector2(screenPt.x, screenPt.y), mouseScreen) <= eraseRadiusScreen)
                {
                    hit = true;
                    break;
                }
            }

            if (hit)
            {
                currentElements.RemoveAt(i);
                if (drawingContainer != null)
                {
                    foreach (Transform child in drawingContainer)
                    {
                        var holder = child.GetComponent<AnnotationStrokeHolder>();
                        if (holder != null && holder.element == el)
                        {
                            Destroy(child.gameObject);
                            break;
                        }
                    }
                }
                Debug.Log("[AnnotationManager] Stroke erased.");
            }
        }
    }

    private void Update()
    {
        if (IsEditingCameraView)
        {
            UpdateCameraEditBannerLiveStatus();

            if (!LeSoCo.UI.SaveReminderPrompt.IsOpen && !LeSoCo.UI.MotionSavedPrompt.IsOpen && !LeSoCo.UI.ModernUITheme.IsAnyInputFieldFocused())
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    ConfirmCameraViewEdit();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelCameraViewEdit(restoreSavedCamera: true);
                    return;
                }
            }
            return;
        }

        // Press Escape to cancel pen / eraser / arrow / circle / star mode, inline edit, or active note
        if (Input.GetKeyDown(KeyCode.Escape) && !LeSoCo.UI.SaveReminderPrompt.IsOpen && !LeSoCo.UI.MotionSavedPrompt.IsOpen)
        {
            if (placementController != null && placementController.isPlacing)
            {
                // Handled by AnnotationPlacementController.Update()
            }
            else if (isPenActive || isEraserActive || isArrowActive || isCircleActive || isStarActive)
            {
                if (isPenActive) SetPenActive(false);
                if (isEraserActive) SetEraserActive(false);
                if (isArrowActive) SetArrowActive(false);
                if (isCircleActive) SetCircleActive(false);
                if (isStarActive) SetStarActive(false);
            }
            else if (LeSoCo.UI.Annotation3DMarker.ActiveMarker != null)
            {
                var activeCard = LeSoCo.UI.Annotation3DMarker.ActiveMarker.noteCard;
                if (activeCard != null && activeCard.IsEditingInline)
                {
                    activeCard.CancelInlineEdit();
                }
                else
                {
                    LeSoCo.UI.Annotation3DMarker.ActiveMarker.CloseNote();
                }
            }
            else if (IsEditingAnnotation)
            {
                CancelEditingAnnotation(closeMarkerNote: true);
            }
        }

        // Optional hover-over-UI detection
        if ((isPenActive || isEraserActive || isArrowActive || isCircleActive || isStarActive) && showDefaultCursorOverUI)
        {
            bool isOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (isOverUI && !isCursorOverUI)
            {
                isCursorOverUI = true;
                ResetCursor();
            }
            else if (!isOverUI && isCursorOverUI)
            {
                isCursorOverUI = false;
                if (isPenActive) ApplyPenCursor();
                else if (isEraserActive) ApplyEraserCursor();
                else if (isArrowActive) ApplyArrowCursor();
                else if (isCircleActive) ApplyCircleCursor();
                else if (isStarActive) ApplyStarCursor();
            }
        }

        // Don't draw or erase if Sketchfab placement mode is active
        if (placementController != null && placementController.isPlacing)
        {
            return;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            // Don't draw or erase if hovering over UI
            pendingEmptyClickClearDrawing = false;
            return;
        }

        // Handle Eraser mode
        if (isEraserActive)
        {
            if (Input.GetMouseButton(0))
            {
                EraseAtMousePosition();
            }
            return;
        }

        // Only draw if drawing tool is active
        if (!isDrawingEnabled && !isPenActive && !isArrowActive && !isCircleActive && !isStarActive)
        {
            // When editing/viewing a published annotation, Annotation3DMarker handles note close & stroke cleanup.
            // For standalone authoring strokes, only clear on a quick non-drag click (never when orbiting the camera).
            if (!IsEditingAnnotation && currentElements.Count > 0)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    emptyClickDownPos = Input.mousePosition;
                    pendingEmptyClickClearDrawing = true;
                }
                else if (Input.GetMouseButtonUp(0) && pendingEmptyClickClearDrawing)
                {
                    pendingEmptyClickClearDrawing = false;
                    if (Vector2.Distance((Vector2)Input.mousePosition, emptyClickDownPos) <= 6f)
                    {
                        CheckClickOutsideToClearDrawing();
                    }
                }
            }
            else
            {
                pendingEmptyClickClearDrawing = false;
            }
            return;
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            StartDrawing();
        }
        else if (Input.GetMouseButton(0) && isDrawing)
        {
            UpdateDrawing();
        }
        else if (Input.GetMouseButtonUp(0) && isDrawing)
        {
            FinishDrawing();
        }
    }

    public float GetCurrentThickness()
    {
        if (currentTool == AnnotationElementType.Freehand)
        {
            return penThickness > 0f ? penThickness : lineThickness;
        }
        return shapeThickness > 0f ? shapeThickness : lineThickness;
    }

    private void StartDrawing()
    {
        isDrawing = true;
        Vector3 mousePos = Input.mousePosition;
        mousePos.z = 1f; // Distance from camera
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(mousePos);
        drawStartPoint = worldPos;

        float activeThickness = GetCurrentThickness();

        currentElement = new AnnotationElement
        {
            elementType = currentTool,
            color = currentColor,
            thickness = activeThickness
        };
        currentElements.Add(currentElement);

        CreateLineRenderer(activeThickness);
        
        if (currentTool == AnnotationElementType.Freehand)
        {
            AddPointToLine(worldPos);
        }
        else
        {
            DrawShape(drawStartPoint, drawStartPoint);
        }
    }

    private void UpdateDrawing()
    {
        Vector3 mousePos = Input.mousePosition;
        mousePos.z = 1f; 
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(mousePos);

        if (currentTool == AnnotationElementType.Freehand)
        {
            float dist = Vector3.Distance(currentLineRenderer.GetPosition(currentLineRenderer.positionCount - 1), worldPos);
            if (dist > 0.003f)
            {
                AddPointToLine(worldPos);
            }
        }
        else
        {
            // For Shapes/Arrows, redraw based on start and current position
            DrawShape(drawStartPoint, worldPos);
        }
    }

    private void FinishDrawing()
    {
        isDrawing = false;
        currentLineRenderer = null;
    }

    private void CreateLineRenderer(float thickness)
    {
        GameObject lrGO = new GameObject("Stroke");
        lrGO.transform.SetParent(drawingContainer);
        var holder = lrGO.AddComponent<AnnotationStrokeHolder>();
        holder.element = currentElement;
        currentLineRenderer = lrGO.AddComponent<LineRenderer>();
        currentLineRenderer.sharedMaterial = lineMaterial;
        currentLineRenderer.startColor = currentColor;
        currentLineRenderer.endColor = currentColor;
        if (currentTool == AnnotationElementType.LineArrow)
        {
            // Crisp thin perimeter border around the solid filled block arrow
            currentLineRenderer.startWidth = 0.0015f;
            currentLineRenderer.endWidth = 0.0015f;
            currentLineRenderer.numCornerVertices = 0;
            currentLineRenderer.numCapVertices = 0;
        }
        else
        {
            currentLineRenderer.startWidth = thickness;
            currentLineRenderer.endWidth = thickness;
            currentLineRenderer.numCornerVertices = 4;
            currentLineRenderer.numCapVertices = 4;
        }
        currentLineRenderer.positionCount = 0;
        currentLineRenderer.useWorldSpace = true;
    }

    private void AddPointToLine(Vector3 point)
    {
        currentLineRenderer.positionCount++;
        currentLineRenderer.SetPosition(currentLineRenderer.positionCount - 1, point);
        
        currentElement.points.Add(new StrokePoint { position = point, timeOffset = 0f });
    }

    private void DrawShape(Vector3 start, Vector3 end)
    {
        currentLineRenderer.positionCount = 0; // Reset
        currentElement.points.Clear();
        
        Vector3 center = (start + end) / 2f;
        float radius = Vector3.Distance(start, end) / 2f;

        if (currentTool == AnnotationElementType.Circle)
        {
            int segments = 32;
            currentLineRenderer.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 pos = center + (mainCamera.transform.right * Mathf.Cos(angle) * radius) + (mainCamera.transform.up * Mathf.Sin(angle) * radius);
                currentLineRenderer.SetPosition(i, pos);
                currentElement.points.Add(new StrokePoint { position = pos });
            }
        }
        else if (currentTool == AnnotationElementType.LineArrow)
        {
            Vector3 camRight = mainCamera.transform.right;
            Vector3 camUp = mainCamera.transform.up;

            Vector3 diff = end - start;
            float dx = Vector3.Dot(diff, camRight);
            float dy = Vector3.Dot(diff, camUp);
            Vector2 dir2D = new Vector2(dx, dy);

            Vector3 dir;
            if (dir2D.sqrMagnitude > 0.0001f)
            {
                dir2D.Normalize();
                dir = (camRight * dir2D.x + camUp * dir2D.y).normalized;
            }
            else
            {
                // Single-click stamp: horizontal to the right matching the reference arrow
                dir2D = new Vector2(1f, 0f);
                dir = camRight;
            }

            // Perpendicular vector strictly in camera view plane (90 degrees counter-clockwise from dir)
            Vector3 perp = (-camRight * dir2D.y + camUp * dir2D.x).normalized;

            // Geometry proportions matching the block arrow in the reference image:
            float totalLen = fixedArrowLength > 0f ? fixedArrowLength : 0.20f;
            float headLenRatio = arrowHeadLengthRatio > 0.05f ? arrowHeadLengthRatio : 0.376f;
            float shaftWidthRatio = arrowShaftWidthRatio > 0.05f ? arrowShaftWidthRatio : 0.42f;
            float thicknessScale = (arrowThicknessScale > 0.05f && arrowThicknessScale <= 2f) ? arrowThicknessScale : 0.5f;

            float headHeight = (totalLen / 2.293f) * thicknessScale;
            float headLen = totalLen * headLenRatio;
            float shaftLen = totalLen - headLen;
            float shaftHeight = headHeight * shaftWidthRatio;

            float halfShaft = shaftHeight * 0.5f;
            float halfHead = headHeight * 0.5f;

            Vector3 arrowStart = start;
            Vector3 arrowEnd = start + dir * totalLen;
            Vector3 junction = start + dir * shaftLen;

            // 7 perimeter vertices of the block arrow
            Vector3 v0 = arrowStart - perp * halfShaft; // Tail bottom corner
            Vector3 v1 = junction - perp * halfShaft;   // Shaft bottom junction
            Vector3 v2 = junction - perp * halfHead;    // Arrowhead bottom barb corner
            Vector3 v3 = arrowEnd;                      // Arrowhead apex / tip
            Vector3 v4 = junction + perp * halfHead;    // Arrowhead top barb corner
            Vector3 v5 = junction + perp * halfShaft;   // Shaft top junction
            Vector3 v6 = arrowStart + perp * halfShaft; // Tail top corner

            // 8 points for closed perimeter outline
            currentLineRenderer.positionCount = 8;
            currentLineRenderer.SetPosition(0, v0);
            currentLineRenderer.SetPosition(1, v1);
            currentLineRenderer.SetPosition(2, v2);
            currentLineRenderer.SetPosition(3, v3);
            currentLineRenderer.SetPosition(4, v4);
            currentLineRenderer.SetPosition(5, v5);
            currentLineRenderer.SetPosition(6, v6);
            currentLineRenderer.SetPosition(7, v0);

            currentElement.points.Add(new StrokePoint { position = v0 });
            currentElement.points.Add(new StrokePoint { position = v1 });
            currentElement.points.Add(new StrokePoint { position = v2 });
            currentElement.points.Add(new StrokePoint { position = v3 });
            currentElement.points.Add(new StrokePoint { position = v4 });
            currentElement.points.Add(new StrokePoint { position = v5 });
            currentElement.points.Add(new StrokePoint { position = v6 });
            currentElement.points.Add(new StrokePoint { position = v0 });

            // Fill solid mesh
            var holder = currentLineRenderer.GetComponent<AnnotationStrokeHolder>();
            if (holder != null)
            {
                Vector3[] meshVerts = new Vector3[] { v0, v1, v2, v3, v4, v5, v6 };
                holder.UpdateArrowMesh(meshVerts, currentColor, lineMaterial);
            }
        }
        else if (currentTool == AnnotationElementType.Star)
        {
            int points = 5;
            int segments = points * 2;
            currentLineRenderer.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float r = (i % 2 == 0) ? radius : radius * 0.4f;
                float angle = i * Mathf.PI * 2f / segments - Mathf.PI / 2f;
                Vector3 pos = center + (mainCamera.transform.right * Mathf.Cos(angle) * r) + (mainCamera.transform.up * Mathf.Sin(angle) * r);
                currentLineRenderer.SetPosition(i, pos);
                currentElement.points.Add(new StrokePoint { position = pos });
            }
        }
        else if (currentTool == AnnotationElementType.Rectangle)
        {
            // Calculate the 4 corners of the rectangle in world space (aligned to camera plane)
            Vector3 camRight = mainCamera.transform.right;
            Vector3 camUp = mainCamera.transform.up;

            // Project end-start onto right and up vectors to find local width and height
            Vector3 diff = end - start;
            float w = Vector3.Dot(diff, camRight);
            float h = Vector3.Dot(diff, camUp);

            Vector3 topLeft = start + camUp * h;
            Vector3 topRight = end;
            Vector3 bottomRight = start + camRight * w;
            Vector3 bottomLeft = start;

            currentLineRenderer.positionCount = 5;
            currentLineRenderer.SetPosition(0, bottomLeft);
            currentLineRenderer.SetPosition(1, topLeft);
            currentLineRenderer.SetPosition(2, topRight);
            currentLineRenderer.SetPosition(3, bottomRight);
            currentLineRenderer.SetPosition(4, bottomLeft);

            currentElement.points.Add(new StrokePoint { position = bottomLeft });
            currentElement.points.Add(new StrokePoint { position = topLeft });
            currentElement.points.Add(new StrokePoint { position = topRight });
            currentElement.points.Add(new StrokePoint { position = bottomRight });
            currentElement.points.Add(new StrokePoint { position = bottomLeft });
        }
    }

    public void ClearDrawing()
    {
        isDrawing = false;
        currentLineRenderer = null;
        currentElement = null;
        if (drawingContainer != null)
        {
            foreach (Transform child in drawingContainer)
            {
                if (child != null)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }
        }
        currentElements.Clear();
    }

    private void CheckClickOutsideToClearDrawing()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        // If clicking on a 3D marker pin or note card, don't clear here
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
        foreach (var h in hits)
        {
            if (h.collider != null && (h.collider.GetComponentInParent<LeSoCo.UI.Annotation3DMarker>() != null || 
                h.collider.GetComponentInParent<LeSoCo.UI.AnnotationNoteCard>() != null))
            {
                return;
            }
        }

        // Empty space clicked while strokes are displayed -> close/clear drawing
        ClearDrawing();
    }

    /// <summary>
    /// Validates whether an annotation can be added at the specified frame under LSC v1.3 rules:
    /// - Annotations can only be added to a tagged Key Pose (no cap on the number of annotations per pose).
    /// </summary>
    public bool CanAddAnnotation(int currentFrame, out string reason, out KeyPoseData matchingPose)
    {
        matchingPose = null;
        var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
        LeSoCoClip clip = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: true) : null;

        var ringBuffer = fileMgr != null ? fileMgr.ringBuffer : FindFirstObjectByType<KinematicRingBuffer>();
        List<KeyPoseData> poses = (clip != null && clip.keyPoses != null && clip.keyPoses.Count > 0)
            ? clip.keyPoses
            : (ringBuffer != null ? ringBuffer.autoKeyPoses : null);

        if (poses != null && poses.Count > 0)
        {
            foreach (var p in poses)
            {
                if (p != null && Mathf.Abs(p.frameIndex - currentFrame) <= 1)
                {
                    matchingPose = p;
                    break;
                }
            }
        }

        if (matchingPose == null)
        {
            reason = "Annotations can only be added on tagged Key Poses. Scrub to a Key Pose or click [+ Tag Pose] first.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public void NotifyCannotAnnotate(string reason)
    {
        Debug.LogWarning($"[AnnotationManager] {reason}");
        var ctrl = FindFirstObjectByType<LeSoCo.UI.ReplayControllerPanel>();
        if (ctrl != null && ctrl.helpText != null)
        {
            ctrl.helpText.text = $"{reason}";
            ctrl.helpText.color = new Color(1f, 0.4f, 0.4f);
        }

        if (placementController == null)
        {
            placementController = GetComponent<LeSoCo.UI.AnnotationPlacementController>();
            if (placementController == null) placementController = gameObject.AddComponent<LeSoCo.UI.AnnotationPlacementController>();
        }

        if (placementController != null)
        {
            placementController.ShowWarningBanner("Annotation Rule", reason, 3.5f);
        }
    }

    public void SaveAnnotation()
    {
        if (IsEditingAnnotation)
        {
            SaveEditedAnnotation();
            return;
        }

        // If an existing note marker was open, close it first
        if (LeSoCo.UI.Annotation3DMarker.ActiveMarker != null)
        {
            LeSoCo.UI.Annotation3DMarker.ActiveMarker.CloseNote();
        }

        int currentFrame = replayManager != null ? replayManager.currentFrame : 0;
        if (!CanAddAnnotation(currentFrame, out string poseReason, out _))
        {
            NotifyCannotAnnotate(poseReason);
            return;
        }

        if (!HasValidComment())
        {
            NotifyCommentRequired();
            return;
        }

        StartNotePlacement();
    }

    /// <summary>
    /// Begins Sketchfab-style note placement mode. Asks the user to click on the character model.
    /// </summary>
    public void StartNotePlacement()
    {
        int currentFrame = replayManager != null ? replayManager.currentFrame : 0;
        if (!CanAddAnnotation(currentFrame, out string poseReason, out _))
        {
            NotifyCannotAnnotate(poseReason);
            return;
        }

        if (!HasValidComment())
        {
            NotifyCommentRequired();
            return;
        }

        // Close any open 3D note card so it doesn't obstruct camera turning or placement
        if (LeSoCo.UI.Annotation3DMarker.ActiveMarker != null)
        {
            LeSoCo.UI.Annotation3DMarker.ActiveMarker.CloseNote();
        }

        // Deactivate all drawing tools so clicks aren't captured by stroke drawing
        SetPenActive(false);
        SetEraserActive(false);
        SetArrowActive(false);
        SetCircleActive(false);
        SetStarActive(false);

        // Ensure colliders are on character model bones
        LeSoCo.UI.CharacterHitboxHelper.EnsureCharacterColliders();

        if (placementController == null)
        {
            placementController = gameObject.GetComponent<LeSoCo.UI.AnnotationPlacementController>();
            if (placementController == null) placementController = gameObject.AddComponent<LeSoCo.UI.AnnotationPlacementController>();
        }

        var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
        LeSoCoClip activeClip = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: true) : null;

        int existingCount = (activeClip != null && activeClip.annotations != null)
            ? activeClip.annotations.Count
            : Object.FindObjectsByType<LeSoCo.UI.Annotation3DMarker>(FindObjectsSortMode.None).Length;
        int nextTag = existingCount + 1;

        isMovingExistingPin = false;
        placementController.StartPlacement(nextTag, OnNotePlacementCompleted, OnNotePlacementCancelled);
    }

    private void OnNotePlacementCompleted(Vector3 surfacePoint, Transform hitBone, Vector3 surfaceNormal)
    {
        int frame = replayManager != null ? replayManager.currentFrame : 0;
        if (!CanAddAnnotation(frame, out string poseReason, out KeyPoseData matchingPose))
        {
            NotifyCannotAnnotate(poseReason);
            return;
        }

        if (!HasValidComment())
        {
            Debug.LogWarning("[AnnotationManager] Cannot complete note placement: Description/comment is required.");
            NotifyCommentRequired();
            return;
        }

        var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
        bool isCoachClip = fileMgr != null && fileMgr.IsCoachTabActive();
        LeSoCoClip attempt = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: true) : null;
        if (attempt == null)
        {
            attempt = new LeSoCoClip
            {
                metadata = new ClipMetadata { title = "Coach Session", isCoachStandard = isCoachClip },
                annotations = new List<SpatialAnnotation>()
            };
        }

        float fps = (attempt.metadata != null && attempt.metadata.fps > 0f) ? attempt.metadata.fps : 60f;
        SpatialAnnotation annotation = new SpatialAnnotation();
        annotation.frameIndex = matchingPose != null ? matchingPose.frameIndex : frame;
        annotation.timeStamp = annotation.frameIndex / fps;
        annotation.keyPoseID = matchingPose != null ? matchingPose.poseID : -1;
        annotation.viewMode = (replayManager != null && replayManager.ShouldShowGhost() && replayManager.isSideBySide) ? "SideBySide" : "Single";
        annotation.cameraFocusPoint = surfacePoint;

        // Record exact body-part bone attachment so this annotation moves seamlessly with the character model
        RecordBoneAttachmentOnAnnotation(annotation, surfacePoint, hitBone, surfaceNormal, isCoachClip);

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null)
        {
            var orbitCam = mainCamera.GetComponent<CoachOrbitCamera>();
            if (orbitCam != null)
            {
                orbitCam.WriteCurrentViewToAnnotation(annotation, markCustomView: pendingSnapshotCustomView);
            }
            else
            {
                annotation.cameraPosition = mainCamera.transform.position;
                annotation.cameraRotation = mainCamera.transform.rotation;
                annotation.fieldOfView = mainCamera.fieldOfView;
                annotation.hasCustomCameraView = pendingSnapshotCustomView;
            }
        }
        pendingSnapshotCustomView = false;
        annotation.elements = CloneAnnotationElements(currentElements);

        if (matchingPose != null)
        {
            matchingPose.confirmedByCoach = true;
        }

        if (toolboxPanel != null)
        {
            string userTitle = toolboxPanel.titleInput != null ? toolboxPanel.titleInput.text.Trim() : "";
            string userComment = toolboxPanel.commentInput != null ? toolboxPanel.commentInput.text.Trim() : "";

            if (!string.IsNullOrEmpty(userTitle) && !userTitle.Equals("Suffix...", System.StringComparison.OrdinalIgnoreCase))
            {
                annotation.title = userTitle;
            }
            else
            {
                string prefix = (attempt.metadata != null && !string.IsNullOrEmpty(attempt.metadata.title))
                    ? attempt.metadata.title + "_Anno_" + (attempt.annotations.Count + 1).ToString("D2")
                    : "Anno_" + (attempt.annotations.Count + 1).ToString("D2");
                annotation.title = prefix;
            }

            annotation.commentText = userComment;
        }

        annotation.tagID = attempt.annotations.Count + 1;
        attempt.annotations.Add(annotation);

        Debug.Log($"Saved Annotation: {annotation.title} at frame {annotation.frameIndex} on character model at {surfacePoint}");

        // Clear authoring canvas and reset toolbox inputs first so description/comment is empty for the next note
        ClearDrawing();
        ResetToolboxInputs();

        // Spawn 3D Marker on the character model attached to the bone and display in View Mode
        var marker = Annotation3DMarker.SpawnMarker(annotation, hitBone, isCoachClip);
        if (marker != null)
        {
            marker.OpenNote(syncToToolboxForEdit: false);
        }

        // Notify ReplayControllerPanel to update navigation
        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null)
        {
            ctrl.RefreshAnnotationNavigation();
        }

        PersistEditedClipIfBackedByFile();
    }

    private void RecordBoneAttachmentOnAnnotation(
        SpatialAnnotation annotation,
        Vector3 surfacePoint,
        Transform hitBone,
        Vector3 surfaceNormal,
        bool isCoachClip)
    {
        if (annotation == null) return;

        HumanBodyBones resolvedBone = (placementController != null)
            ? placementController.LastPlacedBoneType
            : HumanBodyBones.LastBone;
        string partName = (placementController != null)
            ? placementController.LastPlacedBodyPartName
            : "";

        Animator anim = hitBone != null
            ? hitBone.GetComponentInParent<Animator>()
            : CharacterHitboxHelper.ResolveAnimatorForClip(replayManager, isCoachClip);

        if (resolvedBone == HumanBodyBones.LastBone && anim != null && anim.isHuman && hitBone != null)
        {
            foreach (HumanBodyBones b in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (b == HumanBodyBones.LastBone) continue;
                if (anim.GetBoneTransform(b) == hitBone)
                {
                    resolvedBone = b;
                    break;
                }
            }
        }

        if (resolvedBone != HumanBodyBones.LastBone && anim != null && anim.isHuman)
        {
            Transform mappedBone = anim.GetBoneTransform(resolvedBone);
            if (mappedBone != null) hitBone = mappedBone;
        }

        if ((resolvedBone == HumanBodyBones.LastBone || hitBone == null) && anim != null && anim.isHuman)
        {
            if (CharacterHitboxHelper.TrySnapToNearestBodySurface(anim, surfacePoint, out var attach) && attach.isValid)
            {
                resolvedBone = attach.boneType;
                hitBone = attach.boneTransform;
                if (string.IsNullOrEmpty(partName)) partName = attach.bodyPartName;
                annotation.hasBoneAttachment = true;
                annotation.attachedBoneName = resolvedBone.ToString();
                annotation.boneLocalPosition = attach.boneLocalPosition;
                annotation.boneLocalNormal = attach.boneLocalNormal;
                annotation.bodyPartName = partName;
                annotation.cameraFocusPoint = attach.surfaceWorldPoint;
                return;
            }
        }

        if (resolvedBone != HumanBodyBones.LastBone && hitBone != null)
        {
            annotation.hasBoneAttachment = true;
            annotation.attachedBoneName = resolvedBone.ToString();
            annotation.boneLocalPosition = hitBone.InverseTransformPoint(surfacePoint);
            annotation.boneLocalNormal = hitBone.InverseTransformDirection(surfaceNormal);
            annotation.bodyPartName = !string.IsNullOrEmpty(partName) ? partName : resolvedBone.ToString();
        }
    }

    private void OnNotePlacementCancelled()
    {
        Debug.Log("[AnnotationManager] Note placement cancelled by user.");
    }

    // =========================================================================
    // PUBLISHED ANNOTATION EDITING, REPOSITIONING & DELETION
    // =========================================================================

    private static AnnotationElement CloneAnnotationElement(AnnotationElement src)
    {
        if (src == null) return null;
        var copy = new AnnotationElement
        {
            elementType = src.elementType,
            color = src.color,
            thickness = src.thickness,
            center = src.center,
            size = src.size,
            rotation = src.rotation,
            textContent = src.textContent,
            duration = src.duration,
            points = new List<StrokePoint>()
        };
        if (src.points != null)
        {
            for (int i = 0; i < src.points.Count; i++)
            {
                var pt = src.points[i];
                if (pt != null)
                {
                    copy.points.Add(new StrokePoint { position = pt.position, timeOffset = pt.timeOffset });
                }
            }
        }
        return copy;
    }

    private static List<AnnotationElement> CloneAnnotationElements(List<AnnotationElement> source)
    {
        var list = new List<AnnotationElement>();
        if (source == null) return list;
        for (int i = 0; i < source.Count; i++)
        {
            var cloned = CloneAnnotationElement(source[i]);
            if (cloned != null) list.Add(cloned);
        }
        return list;
    }

    private static Annotation3DMarker FindMarkerForAnnotation(SpatialAnnotation annotation)
    {
        if (annotation == null) return null;
        var markers = Object.FindObjectsByType<Annotation3DMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var m in markers)
        {
            if (m != null && m.annotationData == annotation) return m;
        }
        foreach (var m in markers)
        {
            if (m != null && m.annotationData != null && m.annotationData.tagID == annotation.tagID) return m;
        }
        return null;
    }

    private static string GetEditableTitle(SpatialAnnotation annotation)
    {
        if (annotation == null || string.IsNullOrEmpty(annotation.title)) return "";
        string t = annotation.title.Trim();

        int lastAnnoIdx = t.LastIndexOf("_Anno_", System.StringComparison.OrdinalIgnoreCase);
        if (lastAnnoIdx >= 0)
        {
            int afterIdx = lastAnnoIdx + 6;
            while (afterIdx < t.Length && (char.IsDigit(t[afterIdx]) || t[afterIdx] == '_'))
            {
                afterIdx++;
            }
            t = afterIdx < t.Length ? t.Substring(afterIdx).Trim() : "";
        }
        else if (t.StartsWith("Anno_", System.StringComparison.OrdinalIgnoreCase))
        {
            int afterIdx = 5;
            while (afterIdx < t.Length && (char.IsDigit(t[afterIdx]) || t[afterIdx] == '_'))
            {
                afterIdx++;
            }
            t = afterIdx < t.Length ? t.Substring(afterIdx).Trim() : "";
        }

        if (t.Equals("New Note", System.StringComparison.OrdinalIgnoreCase) ||
            t.Equals("Suffix...", System.StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }
        return t;
    }

    private static bool IsAutoGeneratedDefaultTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return true;
        string t = title.Trim();
        int idx = t.LastIndexOf("_Anno_", System.StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
        {
            int after = idx + 6;
            while (after < t.Length && char.IsDigit(t[after])) after++;
            return after == t.Length;
        }
        if (t.StartsWith("Anno_", System.StringComparison.OrdinalIgnoreCase))
        {
            int after = 5;
            while (after < t.Length && char.IsDigit(t[after])) after++;
            return after == t.Length;
        }
        return false;
    }

    /// <summary>
    /// Enters Edit Mode for an already-published SpatialAnnotation, populating the Annotation Toolbox
    /// and optionally opening inline input fields on its 3D Note Card.
    /// </summary>
    public void BeginEditingAnnotation(SpatialAnnotation annotation, Annotation3DMarker marker = null, bool openInlineOnCard = false)
    {
        if (annotation == null) return;

        if (IsEditingCameraView && EditingAnnotation != annotation)
        {
            ExitCameraViewEditKeepCurrentCamera();
        }

        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>() ?? FindFirstObjectByType<AnnotationToolboxPanel>();
        }

        if (marker == null)
        {
            marker = FindMarkerForAnnotation(annotation);
        }

        EditingAnnotation = annotation;
        EditingMarker = marker;

        string cleanTitle = GetEditableTitle(annotation);
        string comment = annotation.commentText ?? "";

        if (toolboxPanel != null)
        {
            toolboxPanel.SetEditModeUI(true, annotation.tagID, IsEditingCameraView);
            isSyncingInputs = true;
            if (toolboxPanel.titleInput != null)
            {
                toolboxPanel.titleInput.SetTextWithoutNotify(cleanTitle);
            }
            if (toolboxPanel.commentInput != null)
            {
                toolboxPanel.commentInput.SetTextWithoutNotify(comment);
            }
            isSyncingInputs = false;
            UpdateSaveButtonVisuals(comment);
        }

        DisplayAnnotationLines(annotation);

        if (openInlineOnCard && marker != null && marker.noteCard != null)
        {
            marker.noteCard.EnterInlineEditUI();
        }
        else if (marker != null && marker.noteCard != null && marker.noteCard.IsEditingInline)
        {
            marker.noteCard.SetDraftTextsWithoutNotify(cleanTitle, comment);
        }

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null && ctrl.helpText != null)
        {
            ctrl.helpText.text = $"Editing Note #{annotation.tagID}: Click VIEW/EDIT VIEW to adjust camera, or edit text/drawings and click SAVE CHANGES.";
            ctrl.helpText.color = ModernUITheme.TextAccentCyan;
        }
    }

    /// <summary>
    /// Synchronizes live draft edits typed inside the 3D AnnotationNoteCard into the 2D AnnotationToolboxPanel.
    /// </summary>
    public void SyncDraftFromCard(string draftTitle, string draftComment)
    {
        if (isSyncingInputs) return;
        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>() ?? FindFirstObjectByType<AnnotationToolboxPanel>();
        }
        if (toolboxPanel == null) return;

        isSyncingInputs = true;
        if (toolboxPanel.titleInput != null)
        {
            toolboxPanel.titleInput.SetTextWithoutNotify(draftTitle ?? "");
        }
        if (toolboxPanel.commentInput != null)
        {
            toolboxPanel.commentInput.SetTextWithoutNotify(draftComment ?? "");
        }
        isSyncingInputs = false;
        UpdateSaveButtonVisuals(draftComment);
    }

    /// <summary>
    /// Reverts uncommitted text and stroke edits back to the saved state of EditingAnnotation while keeping it selected.
    /// </summary>
    public void RevertDraftToSavedAnnotation()
    {
        if (EditingAnnotation == null) return;

        string savedTitle = GetEditableTitle(EditingAnnotation);
        string savedComment = EditingAnnotation.commentText ?? "";

        if (toolboxPanel != null)
        {
            isSyncingInputs = true;
            if (toolboxPanel.titleInput != null) toolboxPanel.titleInput.SetTextWithoutNotify(savedTitle);
            if (toolboxPanel.commentInput != null) toolboxPanel.commentInput.SetTextWithoutNotify(savedComment);
            isSyncingInputs = false;
            UpdateSaveButtonVisuals(savedComment);
        }

        DisplayAnnotationLines(EditingAnnotation);
    }

    /// <summary>
    /// Commits changes (title, description, and drawn strokes) to the currently edited published annotation.
    /// </summary>
    public void SaveEditedAnnotation()
    {
        if (EditingAnnotation == null) return;

        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>() ?? FindFirstObjectByType<AnnotationToolboxPanel>();
        }

        string newTitle = "";
        string newComment = "";

        if (EditingMarker != null && EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline)
        {
            newTitle = EditingMarker.noteCard.inlineTitleInput != null ? EditingMarker.noteCard.inlineTitleInput.text.Trim() : "";
            newComment = EditingMarker.noteCard.inlineCommentInput != null ? EditingMarker.noteCard.inlineCommentInput.text.Trim() : "";
        }
        else if (toolboxPanel != null)
        {
            newTitle = toolboxPanel.titleInput != null ? toolboxPanel.titleInput.text.Trim() : "";
            newComment = toolboxPanel.commentInput != null ? toolboxPanel.commentInput.text.Trim() : "";
        }
        else
        {
            newTitle = GetEditableTitle(EditingAnnotation);
            newComment = EditingAnnotation.commentText ?? "";
        }

        if (string.IsNullOrWhiteSpace(newComment))
        {
            if (EditingMarker != null && EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline)
            {
                EditingMarker.noteCard.ShakeCommentInput();
            }
            NotifyCommentRequired();
            return;
        }

        var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
        LeSoCoClip attempt = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: false) : null;
        string clipPrefix = (attempt != null && attempt.metadata != null && !string.IsNullOrEmpty(attempt.metadata.title))
            ? attempt.metadata.title
            : "Anno";

        if (!string.IsNullOrEmpty(newTitle) && !newTitle.Equals("Suffix...", System.StringComparison.OrdinalIgnoreCase))
        {
            EditingAnnotation.title = newTitle;
        }
        else
        {
            EditingAnnotation.title = clipPrefix == "Anno"
                ? $"Anno_{EditingAnnotation.tagID:D2}"
                : $"{clipPrefix}_Anno_{EditingAnnotation.tagID:D2}";
        }

        EditingAnnotation.commentText = newComment;
        EditingAnnotation.elements = CloneAnnotationElements(currentElements);

        if (EditingMarker == null)
        {
            EditingMarker = FindMarkerForAnnotation(EditingAnnotation);
        }

        if (EditingMarker != null)
        {
            if (EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline)
            {
                EditingMarker.noteCard.ExitInlineEditWithoutSaving();
            }
            EditingMarker.RefreshNoteContent();
        }

        // Sync normalized inputs back to toolbox while staying ready for further review
        if (toolboxPanel != null)
        {
            isSyncingInputs = true;
            if (toolboxPanel.titleInput != null)
                toolboxPanel.titleInput.SetTextWithoutNotify(GetEditableTitle(EditingAnnotation));
            if (toolboxPanel.commentInput != null)
                toolboxPanel.commentInput.SetTextWithoutNotify(EditingAnnotation.commentText);
            isSyncingInputs = false;
            UpdateSaveButtonVisuals(EditingAnnotation.commentText);
        }

        DisplayAnnotationLines(EditingAnnotation);

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null)
        {
            ctrl.RefreshAnnotationNavigation();
            ctrl.SelectAnnotation(EditingAnnotation);
            if (ctrl.helpText != null)
            {
                ctrl.helpText.text = $"Saved edits to Note #{EditingAnnotation.tagID}: {EditingAnnotation.title}";
                ctrl.helpText.color = new Color(0.3f, 1f, 0.45f);
            }
        }

        PersistEditedClipIfBackedByFile();
        Debug.Log($"[AnnotationManager] Updated published Note #{EditingAnnotation.tagID}: '{EditingAnnotation.title}'");
    }

    /// <summary>
    /// Enters interactive Camera View Edit Mode for a published annotation.
    /// Temporarily tucks the 3D Note Card out of the viewport so the coach has an unobstructed view
    /// to orbit, pan, and zoom, with a floating top HUD to Save View, Reset to Saved View, or Cancel.
    /// </summary>
    public void BeginCameraViewEdit(SpatialAnnotation annotation, Annotation3DMarker marker = null)
    {
        if (annotation == null) return;

        if (placementController != null && placementController.isPlacing)
        {
            placementController.CancelPlacement();
        }
        isMovingExistingPin = false;

        if (isPenActive) SetPenActive(false);
        if (isEraserActive) SetEraserActive(false);
        if (isArrowActive) SetArrowActive(false);
        if (isCircleActive) SetCircleActive(false);
        if (isStarActive) SetStarActive(false);
        isDrawingEnabled = false;
        isDrawing = false;

        if (marker == null)
        {
            marker = (EditingAnnotation == annotation && EditingMarker != null)
                ? EditingMarker
                : FindMarkerForAnnotation(annotation);
        }

        if (EditingAnnotation != annotation)
        {
            BeginEditingAnnotation(annotation, marker, openInlineOnCard: false);
        }
        else
        {
            EditingMarker = marker;
        }

        if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>();
        if (replayManager != null && replayManager.isReviewMode && replayManager.currentFrame != annotation.frameIndex)
        {
            replayManager.ForceScrub(annotation.frameIndex);
        }

        // Keep pin highlighted & strokes visible, while temporarily hiding the 3D NoteCard so it doesn't block framing
        Annotation3DMarker.CloseAllOtherNotes(EditingMarker);
        wasCardOpenBeforeCamEdit = false;
        wasInlineEditingBeforeCamEdit = false;

        if (EditingMarker != null)
        {
            EditingMarker.isNoteOpen = true;
            Annotation3DMarker.ActiveMarker = EditingMarker;
            if (EditingMarker.bubbleRenderer != null)
            {
                EditingMarker.bubbleRenderer.material.color = new Color(0.15f, 0.70f, 1.0f, 1.0f);
            }
            if (EditingMarker.noteCard != null)
            {
                wasCardOpenBeforeCamEdit = EditingMarker.noteCard.gameObject.activeSelf;
                wasInlineEditingBeforeCamEdit = EditingMarker.noteCard.IsEditingInline;
                EditingMarker.noteCard.gameObject.SetActive(false);
            }
        }

        IsEditingCameraView = true;

        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>() ?? FindFirstObjectByType<AnnotationToolboxPanel>();
        }
        if (toolboxPanel != null)
        {
            toolboxPanel.SetEditModeUI(true, annotation.tagID, isEditingCameraView: true);
        }

        EnsureCameraEditBannerUI();
        if (cameraEditBannerGO != null)
        {
            cameraEditBannerGO.SetActive(true);
            cameraEditBannerGO.transform.SetAsLastSibling();
        }
        UpdateCameraEditBannerLiveStatus();

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null && ctrl.helpText != null)
        {
            ctrl.helpText.text = $"Editing Camera View for Note #{annotation.tagID}: Orbit, pan, or zoom to frame the shot, then click Save View (or press Enter).";
            ctrl.helpText.color = ModernUITheme.TextAccentCyan;
        }
    }

    /// <summary>
    /// Saves the current 3D camera viewpoint to the edited annotation and exits Camera View Edit Mode.
    /// </summary>
    public void ConfirmCameraViewEdit()
    {
        if (EditingAnnotation == null)
        {
            IsEditingCameraView = false;
            if (cameraEditBannerGO != null) cameraEditBannerGO.SetActive(false);
            return;
        }

        UpdateEditingCameraSnapshot();
        IsEditingCameraView = false;
        if (cameraEditBannerGO != null) cameraEditBannerGO.SetActive(false);

        if (toolboxPanel != null)
        {
            toolboxPanel.SetEditModeUI(true, EditingAnnotation.tagID, isEditingCameraView: false);
        }

        RestoreNoteCardAfterCameraEdit();
    }

    /// <summary>
    /// Cancels Camera View Edit Mode and optionally flies the camera smoothly back to the annotation's stored view.
    /// </summary>
    public void CancelCameraViewEdit(bool restoreSavedCamera = true)
    {
        IsEditingCameraView = false;
        if (cameraEditBannerGO != null) cameraEditBannerGO.SetActive(false);

        if (EditingAnnotation == null) return;

        if (toolboxPanel != null)
        {
            toolboxPanel.SetEditModeUI(true, EditingAnnotation.tagID, isEditingCameraView: false);
        }

        if (restoreSavedCamera)
        {
            ResetCameraToPublishedView();
        }

        RestoreNoteCardAfterCameraEdit();

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null && ctrl.helpText != null)
        {
            ctrl.helpText.text = $"Cancelled camera edit — restored published view for Note #{EditingAnnotation.tagID}.";
            ctrl.helpText.color = ModernUITheme.TextSecondary;
        }
    }

    /// <summary>
    /// Smoothly flies the 3D camera back to the currently saved viewpoint of EditingAnnotation.
    /// </summary>
    public void ResetCameraToPublishedView()
    {
        if (EditingAnnotation == null) return;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        var orbitCam = mainCamera.GetComponent<CoachOrbitCamera>();
        if (orbitCam != null)
        {
            orbitCam.FlyToAnnotation(EditingAnnotation, 0.55f);
        }
        else if (EditingAnnotation.cameraPosition != Vector3.zero)
        {
            mainCamera.transform.position = EditingAnnotation.cameraPosition;
            mainCamera.transform.rotation = EditingAnnotation.cameraRotation;
            mainCamera.fieldOfView = EditingAnnotation.fieldOfView;
        }
    }

    private void ExitCameraViewEditKeepCurrentCamera()
    {
        if (!IsEditingCameraView) return;
        IsEditingCameraView = false;
        if (cameraEditBannerGO != null) cameraEditBannerGO.SetActive(false);

        if (EditingAnnotation != null && toolboxPanel != null)
        {
            toolboxPanel.SetEditModeUI(true, EditingAnnotation.tagID, isEditingCameraView: false);
        }
        RestoreNoteCardAfterCameraEdit();
    }

    private void RestoreNoteCardAfterCameraEdit()
    {
        if (EditingMarker == null && EditingAnnotation != null)
        {
            EditingMarker = FindMarkerForAnnotation(EditingAnnotation);
        }
        if (EditingMarker == null || EditingMarker.noteCard == null) return;

        EditingMarker.isNoteOpen = true;
        Annotation3DMarker.ActiveMarker = EditingMarker;
        EditingMarker.noteCard.gameObject.SetActive(true);
        if (wasInlineEditingBeforeCamEdit)
        {
            EditingMarker.noteCard.EnterInlineEditUI();
        }
        else
        {
            EditingMarker.noteCard.Refresh();
        }
        EditingMarker.noteCard.SetHighlight(true);
    }

    private void UpdateCameraEditBannerLiveStatus()
    {
        if (cameraEditTitleText == null || EditingAnnotation == null) return;

        bool moved = false;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null)
        {
            var orbitCam = mainCamera.GetComponent<CoachOrbitCamera>();
            if (orbitCam != null)
            {
                moved = orbitCam.HasMovedFromAnnotationView(EditingAnnotation);
            }
        }

        string statusBadge = moved
            ? "  <size=82%><color=#FCD34D>• Unsaved Framing</color></size>"
            : "  <size=82%><color=#94A3B8>• Current Saved View</color></size>";
        cameraEditTitleText.text = $"Editing Camera View — Note #{EditingAnnotation.tagID}{statusBadge}";
    }

    private void EnsureCameraEditBannerUI()
    {
        if (cameraEditBannerGO != null) return;

        Canvas targetCanvas = null;
        if (toolboxPanel != null)
        {
            targetCanvas = toolboxPanel.GetComponentInParent<Canvas>();
        }
        if (targetCanvas == null)
        {
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].renderMode != RenderMode.WorldSpace)
                {
                    targetCanvas = canvases[i];
                    break;
                }
            }
        }
        if (targetCanvas == null) return;

        TMP_FontAsset sharedFont = null;
        var sampleTmp = targetCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
        if (sampleTmp != null) sharedFont = sampleTmp.font;

        cameraEditBannerGO = new GameObject(
            "CameraViewEditBanner",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline));
        cameraEditBannerGO.transform.SetParent(targetCanvas.transform, false);

        RectTransform rect = cameraEditBannerGO.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -24f);
        rect.sizeDelta = new Vector2(780f, 82f);
        cameraEditBannerGO.transform.SetAsLastSibling();

        Image bg = cameraEditBannerGO.GetComponent<Image>();
        bg.color = new Color(0.08f, 0.10f, 0.15f, 0.97f);
#if UNITY_EDITOR
        Sprite sprite = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        if (sprite != null) { bg.sprite = sprite; bg.type = Image.Type.Sliced; }
#endif

        Outline outline = cameraEditBannerGO.GetComponent<Outline>();
        outline.effectColor = new Color(0.22f, 0.74f, 0.97f, 0.85f);
        outline.effectDistance = new Vector2(1.8f, -1.8f);

        GameObject rowGO = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowGO.transform.SetParent(cameraEditBannerGO.transform, false);
        RectTransform rowRect = rowGO.GetComponent<RectTransform>();
        rowRect.anchorMin = Vector2.zero;
        rowRect.anchorMax = Vector2.one;
        rowRect.offsetMin = new Vector2(18f, 10f);
        rowRect.offsetMax = new Vector2(-16f, -10f);

        HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        // Viewfinder Icon Badge
        GameObject iconGO = new GameObject("CamBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        iconGO.transform.SetParent(rowGO.transform, false);
        LayoutElement iconLE = iconGO.GetComponent<LayoutElement>();
        iconLE.preferredWidth = 38f;
        iconLE.minWidth = 38f;
        iconLE.preferredHeight = 38f;
        iconLE.flexibleWidth = 0f;
        Image iconBg = iconGO.GetComponent<Image>();
        iconBg.color = ModernUITheme.BtnSnapshot;
        ModernUITheme.ApplyButtonOutline(iconGO, new Color(0.55f, 0.42f, 0.95f, 0.65f));

        GameObject iconTxtGO = new GameObject("Txt", typeof(RectTransform), typeof(TextMeshProUGUI));
        iconTxtGO.transform.SetParent(iconGO.transform, false);
        RectTransform itRect = iconTxtGO.GetComponent<RectTransform>();
        itRect.anchorMin = Vector2.zero;
        itRect.anchorMax = Vector2.one;
        itRect.offsetMin = Vector2.zero;
        itRect.offsetMax = Vector2.zero;
        TextMeshProUGUI iconTMP = iconTxtGO.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) iconTMP.font = sharedFont;
        iconTMP.text = "[O]";
        iconTMP.fontSize = 12.5f;
        iconTMP.fontStyle = FontStyles.Bold;
        iconTMP.color = Color.white;
        iconTMP.alignment = TextAlignmentOptions.Center;
        iconTMP.raycastTarget = false;

        // Text Column
        GameObject textColGO = new GameObject("TextCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        textColGO.transform.SetParent(rowGO.transform, false);
        textColGO.GetComponent<LayoutElement>().flexibleWidth = 1f;

        VerticalLayoutGroup vlg = textColGO.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 3f;
        vlg.childAlignment = TextAnchor.MiddleLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        GameObject titleGO = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        titleGO.transform.SetParent(textColGO.transform, false);
        titleGO.GetComponent<LayoutElement>().minHeight = 24f;
        cameraEditTitleText = titleGO.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) cameraEditTitleText.font = sharedFont;
        cameraEditTitleText.text = "Editing Camera View — Note #1";
        cameraEditTitleText.fontSize = 14.5f;
        cameraEditTitleText.fontStyle = FontStyles.Bold;
        cameraEditTitleText.color = Color.white;
        cameraEditTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        cameraEditTitleText.raycastTarget = false;

        GameObject subGO = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        subGO.transform.SetParent(textColGO.transform, false);
        subGO.GetComponent<LayoutElement>().minHeight = 19f;
        cameraEditSubText = subGO.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) cameraEditSubText.font = sharedFont;
        cameraEditSubText.text = "Drag: Orbit  •  Middle-Drag / WASD: Pan  •  Scroll: Zoom  •  F: Frame All";
        cameraEditSubText.fontSize = 11.5f;
        cameraEditSubText.color = new Color(0.68f, 0.80f, 0.94f, 0.95f);
        cameraEditSubText.alignment = TextAlignmentOptions.MidlineLeft;
        cameraEditSubText.raycastTarget = false;

        // Action Buttons: [Saved View] [Cancel (Esc)] [Save View (Enter)]
        CreateBannerActionButton(
            "SavedView_Btn",
            "Saved View",
            rowGO.transform,
            sharedFont,
            92f,
            ModernUITheme.BtnSlateDark,
            ModernUITheme.BtnSlateBorder,
            "Fly Back to Note's Currently Saved Camera View",
            ResetCameraToPublishedView);

        CreateBannerActionButton(
            "CancelCam_Btn",
            "Cancel (Esc)",
            rowGO.transform,
            sharedFont,
            104f,
            new Color(0.36f, 0.20f, 0.22f, 0.95f),
            new Color(0.85f, 0.32f, 0.36f, 0.55f),
            "Discard Camera Changes & Restore Saved View",
            () => CancelCameraViewEdit(restoreSavedCamera: true));

        CreateBannerActionButton(
            "SaveCam_Btn",
            "Save View (Enter)",
            rowGO.transform,
            sharedFont,
            142f,
            ModernUITheme.BtnPlay,
            new Color(0.15f, 0.85f, 0.60f, 0.70f),
            "Publish Current 3D Camera View to This Annotation",
            ConfirmCameraViewEdit);

        cameraEditBannerGO.SetActive(false);
    }

    private static Button CreateBannerActionButton(
        string name,
        string label,
        Transform parent,
        TMP_FontAsset font,
        float width,
        Color bgColor,
        Color borderColor,
        string tooltip,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnGO = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(LayoutElement),
            typeof(TooltipTrigger));
        btnGO.transform.SetParent(parent, false);

        LayoutElement le = btnGO.GetComponent<LayoutElement>();
        le.preferredWidth = width;
        le.minWidth = width;
        le.preferredHeight = 40f;
        le.minHeight = 40f;
        le.flexibleWidth = 0f;

        Image img = btnGO.GetComponent<Image>();
        img.color = bgColor;
        ModernUITheme.ApplyButtonOutline(btnGO, borderColor);

        TooltipTrigger tt = btnGO.GetComponent<TooltipTrigger>();
        tt.tooltipText = tooltip;

        Button btn = btnGO.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtGO.transform.SetParent(btnGO.transform, false);
        RectTransform tr = txtGO.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(6f, 0f);
        tr.offsetMax = new Vector2(-6f, 0f);

        TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = label;
        tmp.fontSize = 11.8f;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 9.5f;
        tmp.fontSizeMax = 12f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }

    /// <summary>
    /// Updates the saved 3D camera viewpoint of the currently edited annotation to match the current camera.
    /// </summary>
    public void UpdateEditingCameraSnapshot()
    {
        if (EditingAnnotation == null) return;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        var orbitCam = mainCamera.GetComponent<CoachOrbitCamera>();
        if (orbitCam != null)
        {
            orbitCam.WriteCurrentViewToAnnotation(EditingAnnotation, markCustomView: true);
        }
        else
        {
            EditingAnnotation.cameraPosition = mainCamera.transform.position;
            EditingAnnotation.cameraRotation = mainCamera.transform.rotation;
            EditingAnnotation.fieldOfView = mainCamera.fieldOfView;
            EditingAnnotation.hasCustomCameraView = true;
        }
        EditingAnnotation.viewMode = (replayManager != null && replayManager.ShouldShowGhost() && replayManager.isSideBySide) ? "SideBySide" : "Single";

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null && ctrl.helpText != null)
        {
            ctrl.helpText.text = $"Saved new published camera view for Note #{EditingAnnotation.tagID}.";
            ctrl.helpText.color = new Color(0.3f, 1f, 0.45f);
        }

        PersistEditedClipIfBackedByFile();
        Debug.Log($"[AnnotationManager] Updated published camera view for Note #{EditingAnnotation.tagID}.");
    }

    /// <summary>
    /// Allows the user to click a new surface point on the 3D character model to relocate the edited annotation's pin.
    /// </summary>
    public void StartMovingEditedAnnotationPin()
    {
        if (EditingAnnotation == null) return;

        if (IsEditingCameraView)
        {
            ExitCameraViewEditKeepCurrentCamera();
        }

        SetPenActive(false);
        SetEraserActive(false);
        SetArrowActive(false);
        SetCircleActive(false);
        SetStarActive(false);

        LeSoCo.UI.CharacterHitboxHelper.EnsureCharacterColliders();

        if (placementController == null)
        {
            placementController = gameObject.GetComponent<LeSoCo.UI.AnnotationPlacementController>();
            if (placementController == null) placementController = gameObject.AddComponent<LeSoCo.UI.AnnotationPlacementController>();
        }

        if (EditingMarker == null)
        {
            EditingMarker = FindMarkerForAnnotation(EditingAnnotation);
        }

        // Temporarily hide the marker pin so its collider doesn't block character surface raycasts
        if (EditingMarker != null)
        {
            EditingMarker.gameObject.SetActive(false);
        }

        isMovingExistingPin = true;
        placementController.StartPlacement(
            EditingAnnotation.tagID,
            OnMovePinCompleted,
            OnMovePinCancelled,
            customBannerTitle: $"Click on the character model to move Note #{EditingAnnotation.tagID}",
            relocatingExisting: true);
    }

    private void OnMovePinCompleted(Vector3 surfacePoint, Transform hitBone, Vector3 surfaceNormal)
    {
        isMovingExistingPin = false;
        if (EditingAnnotation == null) return;

        if (mainCamera == null) mainCamera = Camera.main;

        var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
        bool isCoachClip = EditingMarker != null ? EditingMarker.isCoachAnnotation : (fileMgr != null && fileMgr.IsCoachTabActive());

        EditingAnnotation.cameraFocusPoint = surfacePoint;
        RecordBoneAttachmentOnAnnotation(EditingAnnotation, surfacePoint, hitBone, surfaceNormal, isCoachClip);

        if (mainCamera != null && !EditingAnnotation.hasCustomCameraView)
        {
            var orbitCam = mainCamera.GetComponent<CoachOrbitCamera>();
            if (orbitCam != null)
            {
                orbitCam.WriteCurrentViewToAnnotation(EditingAnnotation, markCustomView: false);
            }
            else
            {
                EditingAnnotation.cameraPosition = mainCamera.transform.position;
                EditingAnnotation.cameraRotation = mainCamera.transform.rotation;
                EditingAnnotation.fieldOfView = mainCamera.fieldOfView;
            }
        }

        if (EditingMarker == null)
        {
            EditingMarker = FindMarkerForAnnotation(EditingAnnotation);
        }

        if (EditingMarker != null)
        {
            EditingMarker.gameObject.SetActive(true);
            EditingMarker.isCoachAnnotation = isCoachClip;
            if (EditingAnnotation.TryGetAttachedBone(out HumanBodyBones movedBone))
            {
                EditingMarker.attachedBone = movedBone;
                EditingMarker.boneLocalPosition = EditingAnnotation.boneLocalPosition;
            }
            else
            {
                EditingMarker.attachedBone = HumanBodyBones.LastBone;
            }
            EditingMarker.SyncBodyPartAttachment();

            if (!EditingMarker.isNoteOpen)
            {
                EditingMarker.OpenNote(syncToToolboxForEdit: true);
            }
            else
            {
                EditingMarker.RefreshNoteContent();
            }
        }

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null && ctrl.helpText != null)
        {
            ctrl.helpText.text = $"Moved Note #{EditingAnnotation.tagID} to new position on character model.";
            ctrl.helpText.color = new Color(0.3f, 1f, 0.45f);
        }

        PersistEditedClipIfBackedByFile();
        Debug.Log($"[AnnotationManager] Moved Note #{EditingAnnotation.tagID} pin to {surfacePoint}");
    }

    private void OnMovePinCancelled()
    {
        isMovingExistingPin = false;
        if (EditingMarker != null)
        {
            EditingMarker.gameObject.SetActive(true);
        }
        Debug.Log("[AnnotationManager] Moving annotation pin cancelled.");
    }

    /// <summary>
    /// Exits Edit Mode and restores the Annotation Toolbox to blank new-note authoring mode.
    /// </summary>
    public void CancelEditingAnnotation(bool closeMarkerNote = true)
    {
        IsEditingCameraView = false;
        if (cameraEditBannerGO != null) cameraEditBannerGO.SetActive(false);

        if (isMovingExistingPin && placementController != null && placementController.isPlacing)
        {
            placementController.CancelPlacement();
        }
        isMovingExistingPin = false;

        var markerToClose = EditingMarker;
        EditingAnnotation = null;
        EditingMarker = null;

        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>() ?? FindFirstObjectByType<AnnotationToolboxPanel>();
        }
        if (toolboxPanel != null)
        {
            toolboxPanel.SetEditModeUI(false);
        }

        if (closeMarkerNote && markerToClose != null && markerToClose.isNoteOpen)
        {
            markerToClose.CloseNote();
        }
        else
        {
            if (markerToClose != null && markerToClose.noteCard != null && markerToClose.noteCard.IsEditingInline)
            {
                markerToClose.noteCard.ExitInlineEditWithoutSaving();
            }
            ClearDrawing();
            ResetToolboxInputs();
        }
    }

    /// <summary>
    /// Deletes a published annotation, destroys its 3D marker, renumbers remaining tags sequentially (1..N),
    /// and updates timeline navigation.
    /// </summary>
    public void DeleteAnnotation(SpatialAnnotation target)
    {
        if (target == null) return;

        int deletedTag = target.tagID;

        if (EditingAnnotation == target)
        {
            IsEditingCameraView = false;
            if (cameraEditBannerGO != null) cameraEditBannerGO.SetActive(false);
            EditingAnnotation = null;
            EditingMarker = null;
            if (toolboxPanel != null) toolboxPanel.SetEditModeUI(false);
        }

        var marker = FindMarkerForAnnotation(target);
        if (marker != null)
        {
            if (Annotation3DMarker.ActiveMarker == marker)
            {
                Annotation3DMarker.ActiveMarker = null;
            }
            marker.annotationData = null;
            marker.gameObject.SetActive(false);
            Destroy(marker.gameObject);
        }

        var fileMgr = MotionFileManager.Instance;
        LeSoCoClip traineeClip = fileMgr != null ? fileMgr.CurrentTraineeAttempt : null;
        LeSoCoClip coachClip = fileMgr != null ? fileMgr.CurrentCoachStandard : null;

        if (traineeClip != null && traineeClip.annotations != null)
        {
            traineeClip.annotations.Remove(target);
            RenumberClipAnnotations(traineeClip);
        }
        if (coachClip != null && coachClip.annotations != null && coachClip.annotations.Remove(target))
        {
            RenumberClipAnnotations(coachClip);
        }

        // Refresh all remaining 3D markers in the scene so pin numbers and badges match renumbered tagIDs
        var remainingMarkers = Object.FindObjectsByType<Annotation3DMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var m in remainingMarkers)
        {
            if (m != null && m.annotationData != null)
            {
                m.gameObject.name = $"Marker_{m.annotationData.tagID}";
                m.RefreshNoteContent();
            }
        }

        ClearDrawing();
        ResetToolboxInputs();

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null)
        {
            ctrl.RefreshAnnotationNavigation();
            if (ctrl.helpText != null)
            {
                ctrl.helpText.text = $"Deleted Note #{deletedTag}.";
                ctrl.helpText.color = ModernUITheme.TextSecondary;
            }
        }

        PersistEditedClipIfBackedByFile();
        Debug.Log($"[AnnotationManager] Deleted published Note #{deletedTag}.");
    }

    private static void RenumberClipAnnotations(LeSoCoClip clip)
    {
        if (clip == null || clip.annotations == null) return;
        string clipPrefix = (clip.metadata != null && !string.IsNullOrEmpty(clip.metadata.title))
            ? clip.metadata.title
            : "Anno";

        for (int i = 0; i < clip.annotations.Count; i++)
        {
            var ann = clip.annotations[i];
            if (ann == null) continue;
            int newTag = i + 1;
            bool wasDefaultTitle = IsAutoGeneratedDefaultTitle(ann.title);
            ann.tagID = newTag;
            if (wasDefaultTitle)
            {
                ann.title = clipPrefix == "Anno"
                    ? $"Anno_{newTag:D2}"
                    : $"{clipPrefix}_Anno_{newTag:D2}";
            }
        }
    }

    private static void PersistEditedClipIfBackedByFile()
    {
        var fileMgr = MotionFileManager.Instance;
        if (fileMgr == null) return;

        bool isCoachTab = fileMgr.IsCoachTabActive();
        if (isCoachTab && !string.IsNullOrEmpty(fileMgr.LoadedCoachFilePath))
        {
            fileMgr.OverwriteCurrentCoachStandard();
        }
        else if (!isCoachTab && !string.IsNullOrEmpty(fileMgr.LoadedTraineeFilePath))
        {
            fileMgr.OverwriteCurrentTraineeAttempt();
        }
        else if (!string.IsNullOrEmpty(fileMgr.LoadedTraineeFilePath))
        {
            fileMgr.OverwriteCurrentTraineeAttempt();
        }
        else if (!string.IsNullOrEmpty(fileMgr.LoadedCoachFilePath))
        {
            fileMgr.OverwriteCurrentCoachStandard();
        }
    }

    public void ClearAllAnnotations()
    {
        IsEditingCameraView = false;
        if (cameraEditBannerGO != null) cameraEditBannerGO.SetActive(false);
        EditingAnnotation = null;
        EditingMarker = null;
        isMovingExistingPin = false;
        if (toolboxPanel != null) toolboxPanel.SetEditModeUI(false);

        ClearDrawing();
        Annotation3DMarker.ActiveMarker = null;
        
        // Find all spawned 3D markers and destroy them (deactivate first so same-frame queries see 0 markers)
        var markers = Object.FindObjectsByType<Annotation3DMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var marker in markers)
        {
            if (marker != null && marker.gameObject != null)
            {
                marker.annotationData = null;
                marker.gameObject.SetActive(false);
                Destroy(marker.gameObject);
            }
        }
        
        // Reset navigation
        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null)
        {
            ctrl.RefreshAnnotationNavigation();
        }
        Debug.Log("[AnnotationManager] All annotations cleared from scene.");
    }

    /// <summary>
    /// Completely resets all active tools, placement previews, 3D markers, drawings, inputs, and cursors for a new session.
    /// If the user is actively adding or editing an annotation, reset is blocked unless force is true.
    /// </summary>
    public void ResetForNewSession(bool force = false)
    {
        if (!force && IsAddingOrEditingAnnotation(out string blockedReason))
        {
            Debug.LogError($"[AnnotationManager] Reset scene blocked to prevent overwriting current scene: {blockedReason}");
            return;
        }

        if (placementController != null)
        {
            placementController.CancelPlacement();
        }
        var activePlacement = Object.FindFirstObjectByType<LeSoCo.UI.AnnotationPlacementController>();
        if (activePlacement != null && activePlacement != placementController)
        {
            activePlacement.CancelPlacement();
        }

        if (Annotation3DMarker.ActiveMarker != null)
        {
            Annotation3DMarker.ActiveMarker.CloseNote();
            Annotation3DMarker.ActiveMarker = null;
        }

        if (isPenActive) SetPenActive(false);
        if (isEraserActive) SetEraserActive(false);
        if (isArrowActive) SetArrowActive(false);
        if (isCircleActive) SetCircleActive(false);
        if (isStarActive) SetStarActive(false);
        isDrawingEnabled = false;
        isDrawing = false;

        ClearAllAnnotations();
        ClearDrawing();
        ResetToolboxInputs();
        ResetCursor();
    }

    public void RefreshMarkersForActiveMode()
    {
        var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
        if (fileMgr == null)
        {
            ClearAllAnnotations();
            return;
        }

        bool isCoach = fileMgr.IsCoachTabActive();
        LeSoCoClip activeClip = fileMgr.GetActiveModeClip(ensureExists: false);
        LoadAnnotationsFromClip(activeClip, isCoach);
    }

    public void LoadAnnotationsFromClip(LeSoCo.Serialization.LeSoCoClip clip, bool? isCoachOverride = null)
    {
        ClearAllAnnotations();

        if (clip == null || clip.annotations == null || clip.annotations.Count == 0)
        {
            ResetToolboxInputs();
            return;
        }

        bool isCoachClip = isCoachOverride ?? (clip.metadata != null && clip.metadata.isCoachStandard);
        if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>();

        Animator targetAnim = CharacterHitboxHelper.ResolveAnimatorForClip(replayManager, isCoachClip);
        IReadOnlyList<KinematicRingBuffer.FrameData> runtimeFrames = null;
        if (replayManager != null)
        {
            runtimeFrames = isCoachClip ? replayManager.coachBuffer : replayManager.ReviewBuffer;
        }
        CharacterHitboxHelper.ResolveAndAttachClipAnnotations(clip, targetAnim, runtimeFrames, replayManager);

        foreach (var ann in clip.annotations)
        {
            if (ann != null)
            {
                Annotation3DMarker.SpawnMarker(ann, null, isCoachClip);
            }
        }

        ResetToolboxInputs();

        var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
        if (ctrl != null)
        {
            ctrl.RefreshAnnotationNavigation();
            ctrl.RebuildTimelineMarkers();
        }
        Debug.Log($"[AnnotationManager] Loaded {clip.annotations.Count} annotations from clip {clip.metadata?.title}.");
    }

    public void DisplayAnnotationLines(LeSoCo.Serialization.SpatialAnnotation annotation)
    {
        ClearDrawing(); // Clear existing temporary lines

        if (annotation == null || annotation.elements == null) return;

        if (drawingContainer == null)
        {
            drawingContainer = new GameObject("DrawingContainer").transform;
        }

        if (lineMaterial == null)
        {
            Shader overlayShader = Shader.Find("LeSoCo/AlwaysOnTopUnlit");
            lineMaterial = new Material(overlayShader != null ? overlayShader : Shader.Find("Sprites/Default"));
            lineMaterial.color = Color.white;
        }

        foreach (var srcElement in annotation.elements)
        {
            var element = CloneAnnotationElement(srcElement);
            if (element == null) continue;
            currentElements.Add(element);
            GameObject lrGO = new GameObject($"Stroke_{annotation.tagID}");
            lrGO.transform.SetParent(drawingContainer);
            var holder = lrGO.AddComponent<AnnotationStrokeHolder>();
            holder.element = element;
            LineRenderer lr = lrGO.AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMaterial;
            lr.startColor = element.color;
            lr.endColor = element.color;
            if (element.elementType == AnnotationElementType.LineArrow)
            {
                lr.startWidth = 0.0015f;
                lr.endWidth = 0.0015f;
                lr.numCornerVertices = 0;
                lr.numCapVertices = 0;

                if (element.points != null && element.points.Count >= 7)
                {
                    Vector3[] meshVerts = new Vector3[7];
                    for (int i = 0; i < 7; i++) meshVerts[i] = element.points[i].position;
                    holder.UpdateArrowMesh(meshVerts, element.color, lineMaterial);
                }
            }
            else
            {
                lr.startWidth = element.thickness;
                lr.endWidth = element.thickness;
                lr.numCornerVertices = 4;
                lr.numCapVertices = 4;
            }
            lr.useWorldSpace = true;
            
            lr.positionCount = element.points.Count;
            for (int i = 0; i < element.points.Count; i++)
            {
                lr.SetPosition(i, element.points[i].position);
            }
        }
    }

    /// <summary>
    /// Synchronizes a selected published annotation into the Annotation Toolbox for editing.
    /// </summary>
    public void SyncToToolbox(SpatialAnnotation data)
    {
        if (data != null)
        {
            BeginEditingAnnotation(data);
        }
    }

    private void OnToolboxCommentChanged(string val)
    {
        UpdateSaveButtonVisuals(val);
        if (isSyncingInputs) return;

        if (IsEditingAnnotation && EditingMarker != null && EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline)
        {
            string t = (toolboxPanel != null && toolboxPanel.titleInput != null) ? toolboxPanel.titleInput.text : "";
            EditingMarker.noteCard.SetDraftTextsWithoutNotify(t, val);
        }
    }

    private void OnToolboxTitleChanged(string val)
    {
        if (isSyncingInputs) return;

        if (IsEditingAnnotation && EditingMarker != null && EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline)
        {
            string c = (toolboxPanel != null && toolboxPanel.commentInput != null) ? toolboxPanel.commentInput.text : "";
            EditingMarker.noteCard.SetDraftTextsWithoutNotify(val, c);
        }
    }

    /// <summary>
    /// Checks whether description/comments are written down in the toolbox.
    /// Returns true only if non-empty, non-whitespace comment text is present.
    /// </summary>
    public bool HasValidComment()
    {
        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>();
            if (toolboxPanel == null) toolboxPanel = FindFirstObjectByType<AnnotationToolboxPanel>();
        }

        if (toolboxPanel != null && toolboxPanel.commentInput != null)
        {
            return !string.IsNullOrWhiteSpace(toolboxPanel.commentInput.text);
        }

        return false;
    }

    private Coroutine flashCommentCoroutine;

    /// <summary>
    /// Alert feedback when attempting to add or save a note without a description/comment.
    /// Highlights and focuses the input field, shakes it, and displays an informative banner.
    /// </summary>
    public void NotifyCommentRequired()
    {
        Debug.LogWarning("[AnnotationManager] Cannot save note: Description/comment is required.");

        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>();
            if (toolboxPanel == null) toolboxPanel = FindFirstObjectByType<AnnotationToolboxPanel>();
        }

        bool focusedInlineCard = EditingMarker != null && EditingMarker.noteCard != null && EditingMarker.noteCard.IsEditingInline;

        if (!focusedInlineCard && toolboxPanel != null && toolboxPanel.commentInput != null)
        {
            toolboxPanel.commentInput.Select();
            toolboxPanel.commentInput.ActivateInputField();

            if (flashCommentCoroutine != null)
            {
                StopCoroutine(flashCommentCoroutine);
            }
            flashCommentCoroutine = StartCoroutine(FlashCommentInputRoutine(toolboxPanel.commentInput));
        }

        if (placementController == null)
        {
            placementController = GetComponent<LeSoCo.UI.AnnotationPlacementController>();
            if (placementController == null) placementController = gameObject.AddComponent<LeSoCo.UI.AnnotationPlacementController>();
        }

        if (placementController != null)
        {
            placementController.ShowWarningBanner(
                "Description Required",
                IsEditingAnnotation
                    ? "Note description cannot be empty. Enter a description before saving changes."
                    : "Please enter a description or comment in the toolbox before adding a note to the character model.",
                3.0f
            );
        }
    }

    private System.Collections.IEnumerator FlashCommentInputRoutine(TMP_InputField input)
    {
        if (input == null) yield break;

        Image img = input.GetComponent<Image>();
        if (img == null && input.targetGraphic is Image tImg) img = tImg;

        Color originalColor = img != null ? img.color : Color.white;
        Color alertColor = new Color(0.95f, 0.35f, 0.35f, 0.95f); // Soft alert red

        RectTransform rt = input.GetComponent<RectTransform>();
        Vector2 origPos = rt != null ? rt.anchoredPosition : Vector2.zero;

        // Pulse and shake 3 times
        for (int i = 0; i < 3; i++)
        {
            if (img != null) img.color = alertColor;
            if (rt != null) rt.anchoredPosition = origPos + new Vector2(6f, 0f);
            yield return new WaitForSeconds(0.08f);

            if (rt != null) rt.anchoredPosition = origPos - new Vector2(6f, 0f);
            yield return new WaitForSeconds(0.08f);

            if (img != null) img.color = originalColor;
            if (rt != null) rt.anchoredPosition = origPos;
            yield return new WaitForSeconds(0.08f);
        }

        if (img != null) img.color = originalColor;
        if (rt != null) rt.anchoredPosition = origPos;
        flashCommentCoroutine = null;
    }

    /// <summary>
    /// Updates the dynamic prefix label in the toolbox (e.g., Tre_Clip_Anno_01_) to reflect the next annotation tag.
    /// </summary>
    public void UpdateToolboxPrefix()
    {
        if (IsEditingAnnotation) return;

        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>();
            if (toolboxPanel == null) toolboxPanel = FindFirstObjectByType<AnnotationToolboxPanel>();
        }

        TextMeshProUGUI prefixTMP = null;
        if (toolboxPanel != null)
        {
            if (toolboxPanel.prefixText != null)
            {
                prefixTMP = toolboxPanel.prefixText;
            }
            else if (toolboxPanel.titleInput != null && toolboxPanel.titleInput.transform.parent != null)
            {
                Transform pt = toolboxPanel.titleInput.transform.parent.Find("Prefix_Text");
                if (pt != null) prefixTMP = pt.GetComponent<TextMeshProUGUI>();
            }

            if (prefixTMP == null)
            {
                var allTMPs = toolboxPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in allTMPs)
                {
                    if (t != null && t.gameObject.name == "Prefix_Text")
                    {
                        prefixTMP = t;
                        break;
                    }
                }
            }
        }

        if (prefixTMP != null)
        {
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
            LeSoCoClip attempt = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: false) : null;
            int nextNumber = 1;
            string clipTitle = (fileMgr != null && fileMgr.IsCoachTabActive()) ? "Coach_Clip" : "Tre_Clip";

            if (attempt != null)
            {
                if (attempt.annotations != null) nextNumber = attempt.annotations.Count + 1;
                if (attempt.metadata != null && !string.IsNullOrEmpty(attempt.metadata.title))
                {
                    clipTitle = attempt.metadata.title;
                }
            }
            else
            {
                int markerCount = Object.FindObjectsByType<LeSoCo.UI.Annotation3DMarker>(FindObjectsSortMode.None).Length;
                nextNumber = markerCount + 1;
            }

            prefixTMP.text = $"{clipTitle}_Anno_{nextNumber:D2}_";
            if (toolboxPanel != null)
            {
                toolboxPanel.RefreshPrefixScroll();
            }
        }
    }

    /// <summary>
    /// Resets the toolbox inputs to a blank state.
    /// </summary>
    public void ResetToolboxInputs()
    {
        if (toolboxPanel == null)
        {
            toolboxPanel = GetComponent<AnnotationToolboxPanel>();
            if (toolboxPanel == null) toolboxPanel = FindFirstObjectByType<AnnotationToolboxPanel>();
        }

        if (toolboxPanel != null)
        {
            if (!IsEditingAnnotation)
            {
                toolboxPanel.SetEditModeUI(false);
            }

            isSyncingInputs = true;
            if (toolboxPanel.commentInput != null)
            {
                toolboxPanel.commentInput.SetTextWithoutNotify("");
            }
            if (toolboxPanel.titleInput != null)
            {
                toolboxPanel.titleInput.SetTextWithoutNotify("");
            }
            isSyncingInputs = false;
            UpdateSaveButtonVisuals("");
        }

        UpdateToolboxPrefix();
    }

    /// <summary>
    /// Dynamically tints the Save button to reflect whether comment text is ready to be saved.
    /// </summary>
    public void UpdateSaveButtonVisuals(string commentText)
    {
        if (toolboxPanel == null || toolboxPanel.saveButton == null) return;
        Image img = toolboxPanel.saveButton.GetComponent<Image>();
        if (img == null) return;

        bool hasComment = !string.IsNullOrWhiteSpace(commentText);
        if (IsEditingAnnotation)
        {
            img.color = hasComment
                ? ModernUITheme.BtnSave
                : new Color(0.16f, 0.28f, 0.52f, 0.65f);
        }
        else if (hasComment)
        {
            img.color = new Color(0.18f, 0.65f, 0.22f, 1.0f); // Vibrant active green
        }
        else
        {
            img.color = new Color(0.20f, 0.38f, 0.24f, 0.70f); // Muted dimmed green
        }
    }

    /// <summary>
    /// Enforces the UI scale factor (~28% larger) on all Screen-Space canvases for comfortable visibility.
    /// </summary>
    public void EnsureScreenCanvasScaling()
    {
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (var c in canvases)
        {
            if (c != null && c.renderMode != RenderMode.WorldSpace)
            {
                var scaler = c.GetComponent<CanvasScaler>();
                if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize)
                {
                    scaler.scaleFactor = 1.28f;
                }
            }
        }
    }
}

public class AnnotationStrokeHolder : MonoBehaviour
{
    public AnnotationElement element;
    public MeshFilter meshFilter;
    public MeshRenderer meshRenderer;

    public void UpdateArrowMesh(Vector3[] verts, Color color, Material mat)
    {
        if (verts == null || verts.Length < 7) return;

        if (meshFilter == null)
        {
            GameObject fillGO = new GameObject("ArrowFill");
            fillGO.transform.SetParent(transform, false);
            meshFilter = fillGO.AddComponent<MeshFilter>();
            meshRenderer = fillGO.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = mat;
        }

        if (meshRenderer != null && meshRenderer.sharedMaterial == null)
        {
            meshRenderer.sharedMaterial = mat;
        }

        Mesh mesh = meshFilter.sharedMesh;
        if (mesh == null)
        {
            mesh = new Mesh { name = "ArrowBlockMesh" };
            meshFilter.mesh = mesh;
        }

        int[] tris = new int[]
        {
            // Front faces
            0, 1, 5,
            0, 5, 6,
            2, 3, 4,
            // Back faces (double-sided)
            5, 1, 0,
            6, 5, 0,
            4, 3, 2
        };

        Color[] colors = new Color[7];
        for (int i = 0; i < 7; i++) colors[i] = color;

        mesh.Clear();
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.colors = colors;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}

