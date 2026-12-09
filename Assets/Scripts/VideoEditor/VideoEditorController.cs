using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using LeSoCo.Serialization;
using LeSoCo.UI;

namespace LeSoCo.VideoEditor
{
    /// <summary>
    /// Master controller for the LeSoCo Motion Video Editor & Trimmer.
    /// Exclusively supports the native `.lsc` (LeSoCo Motion Clip) format.
    /// Features frame-accurate scrubbing, trimming (In/Out markers), looping,
    /// dynamic kinematic motion playback, and saving trimmed clips strictly as `.lsc` files.
    /// </summary>
    public class VideoEditorController : MonoBehaviour
    {
        public static VideoEditorController Instance { get; private set; }

        public const string SUPPORTED_EXTENSION = ".lsc";

        [Header("Motion & Avatar System")]
        [Tooltip("Optional 3D avatar Animator to pose during playback (e.g. Soccer_Player Pelé).")]
        public Animator avatarAnimator;
        public GameObject avatarInstance;
        public RawImage monitorDisplay;
        public AspectRatioFitter aspectFitter;

        [Header("3D Cinema Viewport & Camera")]
        public Camera cinemaCamera;
        public Button resetCameraButton;
        private RenderTexture cinemaRenderTexture;
        private const int RT_WIDTH = 3840;
        private const int RT_HEIGHT = 2160;

        // Viewport Orbit Camera State
        private float orbitYaw = 0f;
        private float orbitPitch = 11f;
        private float orbitDistance = 2.4f;
        private Vector3 orbitPivot = new Vector3(0f, 1.0f, 0f);
        private Vector3 defaultCameraPosition = new Vector3(0f, 1.45f, -2.4f);
        private Quaternion defaultCameraRotation = Quaternion.Euler(11f, 0f, 0f);
        private bool isOrbitDragging = false;
        private bool isPanDragging = false;
        private Vector2 lastViewportMousePos;
        private float lastViewportClickTime = -1f;

        [Header("Timeline & Scrubbing")]
        public Slider timelineSlider;
        public RectTransform timelineTrackRect;
        public RectTransform trimRangeHighlight;
        public RectTransform trimInMarker;
        public RectTransform trimOutMarker;
        public RectTransform runSegmentHighlight;
        public RectTransform prepSegmentHighlight;
        public RectTransform kickSegmentHighlight;
        public RectTransform followSegmentHighlight;
        public bool hasDetectedRunSegment = false;
        public int detectedRunStartFrame = 0;
        public int detectedRunEndFrame = 0;
        public bool hasDetectedPrepSegment = false;
        public int detectedPrepStartFrame = 0;
        public int detectedPrepEndFrame = 0;
        public bool hasDetectedKickSegment = false;
        public int detectedKickStartFrame = 0;
        public int detectedKickEndFrame = 0;
        public bool hasDetectedFollowSegment = false;
        public int detectedFollowStartFrame = 0;
        public int detectedFollowEndFrame = 0;
        public bool hasUserTriggeredAutoDetect = false;
        private bool isImportingSessionHandoff = false;
        private GameObject poseMarkersContainer;
        private List<GameObject> activePoseMarkers = new List<GameObject>();

        [Header("Timeline Thumbnails & Hover Preview")]
        public GameObject hoverPreviewCard;
        public RawImage hoverPreviewImage;
        public TextMeshProUGUI hoverPreviewText;
        private List<RawImage> filmstripImages = new List<RawImage>();
        private List<Texture2D> generatedThumbnailTextures = new List<Texture2D>();
        private Coroutine thumbnailGenCoroutine = null;
        private const int THUMBNAIL_COUNT = 14;

        [Header("Readout Texts")]
        public TextMeshProUGUI timecodeText;
        public TextMeshProUGUI frameText;
        public TextMeshProUGUI trimInfoText;
        public TextMeshProUGUI clipTitleBadgeText;
        public TextMeshProUGUI statusNotificationText;
        public GameObject placeholderPrompt;

        [Header("Metadata Inputs")]
        public TMP_InputField clipTitleInput;
        public TMP_InputField athleteNameInput;
        public TMP_InputField coachNotesInput;

        [Header("Playback Transport Buttons")]
        public Button playPauseButton;
        public TextMeshProUGUI playPauseButtonText;
        public Button stepBackButton;
        public Button stepForwardButton;
        public Button jumpInButton;
        public Button jumpOutButton;
        public Button prevStageButton;
        public Button nextStageButton;
        public Button jumpPrevStageButton => prevStageButton;
        public Button jumpNextStageButton => nextStageButton;

        [Header("Trim Action Buttons")]
        public Button cutButton;
        public Button cutStartButton;
        public Button cutEndButton;
        public Button markInButton;
        public Button markOutButton;
        public Button resetTrimButton;
        public Button autoDetectStagesButton;
        public UnityEngine.UI.Toggle loopTrimToggle;

        [Header("Playback Speed Buttons")]
        public Button speedQuarterBtn;
        public Button speedHalfBtn;
        public Button speedNormalBtn;
        public Button speedDoubleBtn;

        [Header("File & Scene Navigation Buttons")]
        public Button openLscFileButton;
        public Button newSessionButton;
        public Button importSessionMotionButton;
        public Button sampleLscClipButton;
        public Button saveTrimmedLscButton;
        public Button saveTrimmedToComputerButton;
        public Button backToMainSceneButton;

        [Header("Tutorial & Guide")]
        public Button guideButton;
        public GameObject guideOverlayRoot;
        public VideoEditorTutorialController tutorialController;

        [Header("DaVinci Resolve UI Elements")]
        public RectTransform playheadLine;
        public RectTransform playheadCursor;
        public RectTransform trimDimLeft;
        public RectTransform trimDimRight;
        public TextMeshProUGUI monitorOverlayText;
        public TextMeshProUGUI davinciTimecodeText;
        public TextMeshProUGUI mediaPoolClipTitleText;
        public TextMeshProUGUI mediaPoolClipInfoText;
        public TextMeshProUGUI inspectorDurationText;
        public TextMeshProUGUI inspectorFpsText;
        public TextMeshProUGUI inspectorSensorsText;
        public TextMeshProUGUI inspectorTrimInText;
        public TextMeshProUGUI inspectorTrimOutText;
        public TextMeshProUGUI v1ClipTitleText;
        public RectTransform vuMeterBarL;
        public RectTransform vuMeterBarR;

        [Header("Scene Settings & Navigation")]
        public const string PREF_KEY_PREVIOUS_SCENE = "LeSoCo_PreviousScene";
        public const string PREF_KEY_SESSION_CLIP_PATH = "LeSoCo_ActiveSessionClipPath";
        public const string PREF_KEY_RETURNING_FROM_EDITOR = "LeSoCo_ReturningFromVideoEditor";
        public const string PREF_KEY_SHOW_STAGES_POPUP = "LeSoCo_ShowAutoDetectStagesPopup";
        public static string PreviousSceneName = "";
        public static LeSoCoClip ActiveSessionClip = null;
        public static string ActiveSessionClipPath = "";
        public static string ActiveSessionClipSource = "";
        public static LeSoCoClip SessionTraineeClip = null;
        public static string SessionTraineeClipPath = "";
        public static LeSoCoClip SessionCoachClip = null;
        public static string SessionCoachClipPath = "";
        public static string SessionActiveMode = "Trainee";
        public static bool IsReturningFromEditor = false;
        public static bool ShowStagesPopupOnReturn = false;
        public static LeSoCo.PoseAssess.KickStageDetectionResult LastAutoDetectResult = null;
        public static string LastAutoDetectClipTitle = "";
        public string mainSceneName = "LeSoCo_v4.0.0";

        [Header("Transition Loading Screen")]
        public GameObject loadingScreenOverlay;
        public CanvasGroup loadingCanvasGroup;
        public RectTransform loadingSpinnerRect;
        public TextMeshProUGUI loadingSceneTargetText;
        public RectTransform loadingFillBar;
        public RectTransform loadingTopFillBar;
        public TextMeshProUGUI loadingStatusText;
        public TextMeshProUGUI loadingPercentText;
        private bool isReturningToMainScene = false;
        private Coroutine returnRoutine;

        /// <summary>
        /// Call this method to open the Video Editor while automatically remembering the calling scene
        /// and capturing any active motion recording/attempt from the current coach session.
        /// </summary>
        public static void OpenVideoEditor()
        {
            string currentScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(currentScene) && currentScene != "VideoEditor")
            {
                PreviousSceneName = currentScene;
                PlayerPrefs.SetString(PREF_KEY_PREVIOUS_SCENE, currentScene);
                PlayerPrefs.Save();
            }

            // Preserve the user's customized Coach UI layout & panel states before unloading the Coach UI scene
            LeSoCo.UI.WorkspaceManager.CaptureCoachUISnapshot();

            // Capture active motion from the current session before unloading this scene
            CaptureMotionFromActiveSession();

            SceneManager.LoadScene("VideoEditor");
        }

        /// <summary>
        /// Captures active motion from the coach session (Trainee attempt, Coach standard, or Ring Buffer recording).
        /// </summary>
        public static void CaptureMotionFromActiveSession()
        {
            try
            {
                var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance;
                if (fileMgr == null) fileMgr = UnityEngine.Object.FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>();

                var dash = UnityEngine.Object.FindFirstObjectByType<LeSoCo.UI.RecordingDashboardPanel>();
                bool isCoachActive = dash != null && dash.currentTargetMode == LeSoCo.UI.RecordingDashboardPanel.RecordTargetMode.Coach;
                SessionActiveMode = isCoachActive ? "Coach" : "Trainee";

                if (fileMgr != null)
                {
                    if (fileMgr.CurrentTraineeAttempt != null && fileMgr.CurrentTraineeAttempt.HasMotionFrames(1))
                    {
                        SessionTraineeClip = fileMgr.CurrentTraineeAttempt;
                        SessionTraineeClipPath = fileMgr.LoadedTraineeFilePath;
                    }
                    if (fileMgr.CurrentCoachStandard != null && fileMgr.CurrentCoachStandard.HasMotionFrames(1))
                    {
                        SessionCoachClip = fileMgr.CurrentCoachStandard;
                        SessionCoachClipPath = fileMgr.LoadedCoachFilePath;
                    }

                    if (isCoachActive && SessionCoachClip != null)
                    {
                        ActiveSessionClip = SessionCoachClip;
                        ActiveSessionClipPath = SessionCoachClipPath;
                        ActiveSessionClipSource = "Coach Standard";
                        PersistSessionHandoff(ActiveSessionClip, ActiveSessionClipPath);
                        return;
                    }
                    else if (SessionTraineeClip != null)
                    {
                        ActiveSessionClip = SessionTraineeClip;
                        ActiveSessionClipPath = SessionTraineeClipPath;
                        ActiveSessionClipSource = "Trainee Attempt";
                        PersistSessionHandoff(ActiveSessionClip, ActiveSessionClipPath);
                        return;
                    }
                    else if (SessionCoachClip != null)
                    {
                        ActiveSessionClip = SessionCoachClip;
                        ActiveSessionClipPath = SessionCoachClipPath;
                        ActiveSessionClipSource = "Coach Standard";
                        PersistSessionHandoff(ActiveSessionClip, ActiveSessionClipPath);
                        return;
                    }
                }

                // 2. Check KinematicRingBuffer for recorded frames
                var ringBuffer = UnityEngine.Object.FindFirstObjectByType<KinematicRingBuffer>();
                if (ringBuffer != null)
                {
                    var frames = ringBuffer.LastPolishedSnapshot ?? (ringBuffer.GetCurrentBuffer() as List<KinematicRingBuffer.FrameData>);
                    if (frames != null && frames.Count > 0)
                    {
                        float fps = ringBuffer.targetFPS > 0 ? ringBuffer.targetFPS : 60f;
                        var meta = new ClipMetadata
                        {
                            title = $"Coach_Recording_{DateTime.Now:HHmmss}",
                            athleteName = "Session Athlete",
                            fps = fps,
                            durationSeconds = (float)frames.Count / fps,
                            sensorCount = 12,
                            appVersion = "LeSoCo_v4.0.0"
                        };
                        var raw = ringBuffer.LastRawSnapshot;
                        ActiveSessionClip = LeSoCoClip.CreateFromBuffer(new List<KinematicRingBuffer.FrameData>(frames), meta, raw != null ? new List<KinematicRingBuffer.FrameData>(raw) : null, ringBuffer.autoKeyPoses);
                        ActiveSessionClipSource = "Ring Buffer Recording";
                        ActiveSessionClipPath = "";
                        SessionTraineeClip = ActiveSessionClip;
                        SessionTraineeClipPath = "";
                        PersistSessionHandoff(ActiveSessionClip, "");
                        return;
                    }
                }

                // 3. Check ReplayManager review buffer
                var replayMgr = UnityEngine.Object.FindFirstObjectByType<ReplayManager>();
                if (replayMgr != null && replayMgr.FilteredBuffer != null && replayMgr.FilteredBuffer.Count > 0)
                {
                    var meta = new ClipMetadata
                    {
                        title = $"Review_Session_{DateTime.Now:HHmmss}",
                        athleteName = "Athlete",
                        fps = 60f,
                        durationSeconds = (float)replayMgr.FilteredBuffer.Count / 60f,
                        sensorCount = 12,
                        appVersion = "LeSoCo_v4.0.0"
                    };
                    ActiveSessionClip = LeSoCoClip.CreateFromBuffer(new List<KinematicRingBuffer.FrameData>(replayMgr.FilteredBuffer), meta, replayMgr.RawBuffer);
                    ActiveSessionClipSource = "Review Replay Buffer";
                    ActiveSessionClipPath = "";
                    SessionTraineeClip = ActiveSessionClip;
                    SessionTraineeClipPath = "";
                    PersistSessionHandoff(ActiveSessionClip, "");
                    return;
                }

                // 4. Fallback: if ActiveSessionClip is already populated in memory (e.g. from editor), preserve it
                if (ActiveSessionClip != null && ActiveSessionClip.HasMotionFrames(1))
                {
                    PersistSessionHandoff(ActiveSessionClip, ActiveSessionClipPath);
                    return;
                }

                // If no active motion frames were captured from the session, clear any previous handoffs
                ClearActiveSessionHandoff();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[VideoEditorController] CaptureMotionFromActiveSession warning: {ex.Message}");
                ClearActiveSessionHandoff();
            }
        }

        /// <summary>
        /// Clears any cached motion handoff data, in-memory clips, and persisted player prefs
        /// so that new sessions always start with a clean slate.
        /// </summary>
        public static void ClearActiveSessionHandoff()
        {
            ActiveSessionClip = null;
            ActiveSessionClipPath = "";
            ActiveSessionClipSource = "";
            SessionTraineeClip = null;
            SessionTraineeClipPath = "";
            SessionCoachClip = null;
            SessionCoachClipPath = "";
            SessionActiveMode = "Trainee";
            IsReturningFromEditor = false;
            ShowStagesPopupOnReturn = false;
            LastAutoDetectResult = null;
            LastAutoDetectClipTitle = "";
            LeSoCo.UI.MotionStagePlayingPopup.ClearStages();
            if (PlayerPrefs.HasKey(PREF_KEY_SESSION_CLIP_PATH))
            {
                PlayerPrefs.DeleteKey(PREF_KEY_SESSION_CLIP_PATH);
            }
            if (PlayerPrefs.HasKey(PREF_KEY_RETURNING_FROM_EDITOR))
            {
                PlayerPrefs.DeleteKey(PREF_KEY_RETURNING_FROM_EDITOR);
            }
            if (PlayerPrefs.HasKey(PREF_KEY_SHOW_STAGES_POPUP))
            {
                PlayerPrefs.DeleteKey(PREF_KEY_SHOW_STAGES_POPUP);
            }
            PlayerPrefs.Save();
        }

        private static void PersistSessionHandoff(LeSoCoClip clip, string originalPath)
        {
            if (clip == null) return;
            try
            {
                if (!string.IsNullOrEmpty(originalPath) && File.Exists(originalPath))
                {
                    PlayerPrefs.SetString(PREF_KEY_SESSION_CLIP_PATH, originalPath);
                    PlayerPrefs.Save();
                    ActiveSessionClipPath = originalPath;
                    return;
                }

                // If path doesn't exist, store in temporaryCachePath so we NEVER automatically save files into user's recordings library
                string tempDir = Application.temporaryCachePath;
                if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);
                string tempFile = Path.Combine(tempDir, "LeSoCo_Session_Handoff.tmp");

                MotionSerializer.SaveClipToFile(clip, tempFile, prettyPrint: false);
                PlayerPrefs.SetString(PREF_KEY_SESSION_CLIP_PATH, tempFile);
                PlayerPrefs.Save();
                ActiveSessionClipPath = tempFile;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[VideoEditorController] PersistSessionHandoff error: {ex.Message}");
            }
        }

        // Runtime .lsc clip state
        private LeSoCoClip currentClip;
        private List<KinematicRingBuffer.FrameData> runtimeFrames = new List<KinematicRingBuffer.FrameData>();
        private List<KinematicRingBuffer.FrameData> rawRuntimeFrames = new List<KinematicRingBuffer.FrameData>();
        private string loadedFilePath = "";
        private int currentFrame = 0;
        private float floatFrameIndex = 0f;
        private int trimInFrame = 0;
        private int trimOutFrame = 0;
        private bool hasCutStart = false;
        private bool hasTrimmedClipInEditor = false;
        private bool hasUserSavedTrimmedClip = false;
        private LeSoCoClip savedTrimmedClip = null;
        private string savedTrimmedClipPath = "";
        private bool isPlaying = false;
        private bool isUserScrubbing = false;
        private bool wasPlayingBeforeScrub = false;
        private bool isDraggingTrimIn = false;
        private bool isDraggingTrimOut = false;
        private bool isDraggingPlayhead = false;
        private float playbackSpeed = 1.0f;
        private Coroutine notificationCoroutine;
        private bool isFileDialogOpen = false;
        private float lastFileDialogTime = 0f;

        // Viewport procedural texture generator for motion visualization
        private Texture2D monitorTexture;
        private Color[] clearPixels;
        private const int TEX_WIDTH = 960;
        private const int TEX_HEIGHT = 540;

        public LeSoCoClip CurrentClip => currentClip;
        public bool HasClipLoaded => currentClip != null && runtimeFrames != null && runtimeFrames.Count > 0;
        public int TotalFrames => runtimeFrames != null ? runtimeFrames.Count : 0;
        public int CurrentFrame => currentFrame;
        public float NativeFPS => (currentClip?.metadata != null && currentClip.metadata.fps > 0) ? currentClip.metadata.fps : 60f;
        public bool IsPlaying => isPlaying;

        /// <summary>
        /// Indicates whether the onboarding walkthrough tutorial or fallback guide overlay is currently active.
        /// When active, motion playback is disabled.
        /// </summary>
        public bool IsTutorialActive
        {
            get
            {
                if (tutorialController != null && tutorialController.isTutorialActive) return true;
                if (VideoEditorTutorialController.Instance != null && VideoEditorTutorialController.Instance.isTutorialActive) return true;
                if (guideOverlayRoot != null && guideOverlayRoot.activeSelf) return true;
                return false;
            }
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this) { Destroy(gameObject); return; }

            // Auto-detect previous scene/screen
            if (!string.IsNullOrEmpty(PreviousSceneName))
            {
                mainSceneName = PreviousSceneName;
            }
            else if (PlayerPrefs.HasKey(PREF_KEY_PREVIOUS_SCENE))
            {
                string savedScene = PlayerPrefs.GetString(PREF_KEY_PREVIOUS_SCENE);
                if (!string.IsNullOrEmpty(savedScene) && savedScene != "VideoEditor")
                {
                    mainSceneName = savedScene;
                }
            }

            InitMonitorTexture();
            EnsureUIBuilt();
            AutoBindReferencesIfMissing();
            EnsureCinema3DEnvironment();
            EnsureTutorialController();
        }

        private void Start()
        {
            FindAvatarInSceneIfMissing();
            EnsureCinema3DEnvironment();
            RegisterUIEvents();
            UpdateControlsInteractable(false);
            UpdateMetricsReadouts();
            ShowNotification("LeSoCo Video Editor initialized. Supports .lsc motion clips only.", 4f);

            if (guideButton != null)
            {
                guideButton.onClick.RemoveAllListeners();
                guideButton.onClick.AddListener(ToggleGuideOverlay);
            }

            // Auto-import motion from previous coach session if available
            TryAutoImportMotionFromPreviousScreen();

            // Ensure character model is only visible when motion is loaded
            UpdateAvatarVisibility();

            // Register comprehensive hover tooltips
            SetupTooltips();
        }

        private void Update()
        {
            UpdateAvatarVisibility();

            // Shortcut for Video Editor guide / tutorial (F1)
            if (Input.GetKeyDown(KeyCode.F1))
            {
                ToggleGuideOverlay();
            }

            // Escape closes guide overlay or tutorial if open
            if (tutorialController != null && tutorialController.isTutorialActive)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    tutorialController.CloseTutorial();
                    return;
                }
            }
            else if (guideOverlayRoot != null && guideOverlayRoot.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            {
                guideOverlayRoot.SetActive(false);
                return;
            }

            // If tutorial or guide overlay is active:
            // Ensure playback is paused and prevent keyboard navigation / playback shortcuts
            if (IsTutorialActive)
            {
                if (isPlaying)
                {
                    PauseClip();
                }

                // If user presses Space during tutorial, provide immediate informative feedback
                if (IsSpaceBarDown())
                {
                    ShowNotification("Motion playback is disabled during the tutorial.", 2.5f);
                }

                return;
            }

            // Deselect any UI elements (buttons/sliders/toggles) so Space bar is never consumed as a UI Submit action
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                GameObject sel = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
                if (sel != null && sel.GetComponentInParent<TMP_InputField>() == null && sel.GetComponentInParent<UnityEngine.UI.InputField>() == null)
                {
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                }
            }

            // Handle keyboard shortcuts (Space bar to start/stop motion, I/O for trim, Arrow keys for stepping)
            // Available whenever the user is not actively typing into an input field
            if (!IsAnyInputFieldActivelyFocused())
            {
                HandleKeyboardShortcuts();
            }

            if (!HasClipLoaded) return;

            // Playback progression
            if (isPlaying && !isUserScrubbing)
            {
                AdvancePlayback(Time.deltaTime);
            }

            // Animate Fairlight peak meter
            UpdateFairlightMixer(runtimeFrames != null && currentFrame < runtimeFrames.Count ? runtimeFrames[currentFrame] : null);
        }

        private void OnDestroy()
        {
            ClearTimelineThumbnails();

            if (monitorTexture != null)
            {
                Destroy(monitorTexture);
                monitorTexture = null;
            }

            if (cinemaRenderTexture != null)
            {
                if (cinemaCamera != null && cinemaCamera.targetTexture == cinemaRenderTexture)
                {
                    cinemaCamera.targetTexture = null;
                }
                cinemaRenderTexture.Release();
                Destroy(cinemaRenderTexture);
                cinemaRenderTexture = null;
            }
        }

        #region Setup & Auto-Binding

        private void InitMonitorTexture()
        {
            monitorTexture = new Texture2D(TEX_WIDTH, TEX_HEIGHT, TextureFormat.RGBA32, false)
            {
                name = "LSC_MonitorTexture",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            clearPixels = new Color[TEX_WIDTH * TEX_HEIGHT];
            Color bgColor = ModernUITheme.PanelBg;
            for (int i = 0; i < clearPixels.Length; i++) clearPixels[i] = bgColor;
            monitorTexture.SetPixels(clearPixels);
            monitorTexture.Apply();
        }

        private void FindAvatarInSceneIfMissing()
        {
            if (avatarAnimator == null)
            {
                var animators = FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var anim in animators)
                {
                    if (anim.isHuman)
                    {
                        avatarAnimator = anim;
                        avatarInstance = anim.gameObject;
                        break;
                    }
                }
            }

            if (avatarInstance == null)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (scene.isLoaded)
                {
                    var rootObjs = scene.GetRootGameObjects();
                    foreach (var root in rootObjs)
                    {
                        if (root.name.Contains("Soccer_Player") || root.name.Contains("Pele"))
                        {
                            avatarInstance = root;
                            if (avatarAnimator == null)
                            {
                                avatarAnimator = root.GetComponent<Animator>() ?? root.GetComponentInChildren<Animator>();
                            }
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Controls character model visibility: the 3D avatar is only shown when an active motion clip is loaded.
        /// </summary>
        public void UpdateAvatarVisibility()
        {
            bool hasMotion = HasClipLoaded;

            if (avatarInstance == null)
            {
                FindAvatarInSceneIfMissing();
            }

            if (avatarInstance != null)
            {
                if (avatarInstance.activeSelf != hasMotion)
                {
                    avatarInstance.SetActive(hasMotion);
                }
            }
            else if (avatarAnimator != null)
            {
                if (avatarAnimator.gameObject.activeSelf != hasMotion)
                {
                    avatarAnimator.gameObject.SetActive(hasMotion);
                }
            }
        }

        /// <summary>
        /// Ensures the 3D Pelé Athlete Character, Stadium Ground Turf, Directional Lighting,
        /// and dedicated 3D Cinema Camera are initialized and rendering into the Cinema Monitor viewport.
        /// Matches the 3D athlete appearance in Picture 1.
        /// </summary>
        public void EnsureCinema3DEnvironment()
        {
            try
            {
                // 1. Initialize High-Fidelity RenderTexture
                if (cinemaRenderTexture == null)
                {
                    cinemaRenderTexture = new RenderTexture(RT_WIDTH, RT_HEIGHT, 24, RenderTextureFormat.ARGB32)
                    {
                        name = "Cinema_Viewport_RT",
                        antiAliasing = 4,
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    cinemaRenderTexture.Create();
                }

                // 2. Locate or instantiate 3D Pelé Athlete Avatar
                if (avatarAnimator == null)
                {
                    FindAvatarInSceneIfMissing();
                }

                if (avatarAnimator == null)
                {
                    GameObject playerPrefab = Resources.Load<GameObject>("Soccer_Player");
                    if (playerPrefab != null)
                    {
                        GameObject playerGO = Instantiate(playerPrefab, Vector3.zero, Quaternion.Euler(0, 180f, 0));
                        playerGO.name = "Soccer_Player_Pele";
                        avatarInstance = playerGO;
                        avatarAnimator = playerGO.GetComponent<Animator>() ?? playerGO.GetComponentInChildren<Animator>();
                    }
                }

                if (avatarAnimator != null && avatarInstance == null)
                {
                    avatarInstance = avatarAnimator.gameObject;
                }

                // Ensure avatar root position and rotation are calibrated to match Picture 1
                if (avatarInstance != null)
                {
                    avatarInstance.transform.position = Vector3.zero;
                    avatarInstance.transform.rotation = Quaternion.Euler(0, 180f, 0);
                }

                UpdateAvatarVisibility();

                // 3. Ground Pitch Turf Plane
                GameObject pitchGround = GameObject.Find("Stadium_Pitch_Ground");
                if (pitchGround == null)
                {
                    pitchGround = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    pitchGround.name = "Stadium_Pitch_Ground";
                    pitchGround.transform.position = Vector3.zero;
                    pitchGround.transform.localScale = new Vector3(25f, 1f, 25f);
                    var mr = pitchGround.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.receiveShadows = true;
                        Shader standardLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        if (standardLit != null)
                        {
                            Material mat = new Material(standardLit);
                            mat.color = new Color(0.50f, 0.54f, 0.58f, 1.0f);
                            mat.SetFloat("_Smoothness", 0.15f);
                            mr.material = mat;
                        }
                    }
                }

                // 4. Directional Lighting with Soft Shadows
                Light dirLight = null;
                var lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var l in lights)
                {
                    if (l.type == LightType.Directional) { dirLight = l; break; }
                }
                if (dirLight == null)
                {
                    GameObject lightGO = new GameObject("Directional Light", typeof(Light));
                    dirLight = lightGO.GetComponent<Light>();
                    dirLight.type = LightType.Directional;
                }
                dirLight.color = Color.white;
                dirLight.intensity = 1.15f;
                dirLight.shadows = LightShadows.Soft;
                dirLight.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

                // 5. Cinema 3D Viewport Camera
                if (cinemaCamera == null)
                {
                    GameObject camGO = GameObject.Find("Cinema_3DCamera");
                    if (camGO != null) cinemaCamera = camGO.GetComponent<Camera>();
                }

                if (cinemaCamera == null)
                {
                    GameObject camGO = new GameObject("Cinema_3DCamera", typeof(Camera));
                    cinemaCamera = camGO.GetComponent<Camera>();
                }

                cinemaCamera.clearFlags = CameraClearFlags.Skybox;
                cinemaCamera.nearClipPlane = 0.1f;
                cinemaCamera.farClipPlane = 500f;
                cinemaCamera.fieldOfView = 50f;
                cinemaCamera.targetTexture = cinemaRenderTexture;

                var urpCamType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (urpCamType != null && cinemaCamera.GetComponent(urpCamType) == null)
                {
                    cinemaCamera.gameObject.AddComponent(urpCamType);
                }

                UpdateCinemaCameraTransform();

                // 6. Bind monitor display texture to 3D Cinema render texture
                if (monitorDisplay != null && cinemaRenderTexture != null)
                {
                    monitorDisplay.texture = cinemaRenderTexture;
                    monitorDisplay.color = Color.white;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[VideoEditorController] EnsureCinema3DEnvironment warning: {ex.Message}");
            }
        }

        public void UpdateCinemaCameraTransform()
        {
            if (cinemaCamera == null) return;
            Quaternion rot = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            Vector3 pos = orbitPivot + rot * new Vector3(0f, 0f, -orbitDistance);
            cinemaCamera.transform.position = pos;
            cinemaCamera.transform.rotation = rot;
        }

        public void ResetCinemaCamera()
        {
            orbitYaw = 0f;
            orbitPitch = 11f;
            orbitDistance = 2.4f;
            orbitPivot = new Vector3(0f, 1.0f, 0f);
            UpdateCinemaCameraTransform();
            ShowNotification("Cinema camera reset to center 3D athlete view.", 2.5f);
        }

        private void RegisterUIEvents()
        {
            if (playPauseButton != null)
                playPauseButton.onClick.AddListener(TogglePlayPause);

            if (stepBackButton != null)
                stepBackButton.onClick.AddListener(() => StepFrames(-1));

            if (stepForwardButton != null)
                stepForwardButton.onClick.AddListener(() => StepFrames(1));

            if (cutButton != null)
                cutButton.onClick.AddListener(CutAtCurrentFrame);

            if (cutStartButton != null)
                cutStartButton.onClick.AddListener(SetTrimInToCurrent);

            if (cutEndButton != null)
                cutEndButton.onClick.AddListener(SetTrimOutToCurrent);

            if (markInButton != null)
                markInButton.onClick.AddListener(SetTrimInToCurrent);

            if (markOutButton != null)
                markOutButton.onClick.AddListener(SetTrimOutToCurrent);

            if (jumpInButton != null)
                jumpInButton.onClick.AddListener(JumpToTrimIn);

            if (jumpOutButton != null)
                jumpOutButton.onClick.AddListener(JumpToTrimOut);

            if (prevStageButton != null)
            {
                prevStageButton.onClick.RemoveAllListeners();
                prevStageButton.onClick.AddListener(JumpToPrevStage);
            }

            if (nextStageButton != null)
            {
                nextStageButton.onClick.RemoveAllListeners();
                nextStageButton.onClick.AddListener(JumpToNextStage);
            }

            if (resetTrimButton != null)
                resetTrimButton.onClick.AddListener(ResetTrim);

            if (autoDetectStagesButton != null)
                autoDetectStagesButton.onClick.AddListener(() => AutoDetectFourStages());

            if (speedQuarterBtn != null)
                speedQuarterBtn.onClick.AddListener(() => SetPlaybackSpeed(0.25f));

            if (speedHalfBtn != null)
                speedHalfBtn.onClick.AddListener(() => SetPlaybackSpeed(0.5f));

            if (speedNormalBtn != null)
                speedNormalBtn.onClick.AddListener(() => SetPlaybackSpeed(1.0f));

            if (speedDoubleBtn != null)
                speedDoubleBtn.onClick.AddListener(() => SetPlaybackSpeed(2.0f));

            if (openLscFileButton != null)
            {
                openLscFileButton.onClick.RemoveAllListeners();
                openLscFileButton.onClick.AddListener(PromptOpenLscClip);
            }

            if (importSessionMotionButton != null)
            {
                importSessionMotionButton.onClick.RemoveAllListeners();
                importSessionMotionButton.onClick.AddListener(() => ImportFromPreviousScreen());
            }

            if (sampleLscClipButton != null)
            {
                sampleLscClipButton.onClick.RemoveAllListeners();
                sampleLscClipButton.onClick.AddListener(LoadSampleDemoClip);
            }

            if (saveTrimmedLscButton != null)
            {
                saveTrimmedLscButton.onClick.RemoveAllListeners();
                saveTrimmedLscButton.onClick.AddListener(QuickSaveTrimmedLsc);
            }

            if (saveTrimmedToComputerButton != null)
            {
                saveTrimmedToComputerButton.onClick.RemoveAllListeners();
                saveTrimmedToComputerButton.onClick.AddListener(PromptSaveTrimmedLscToComputer);
            }

            if (newSessionButton != null)
            {
                newSessionButton.onClick.RemoveAllListeners();
                newSessionButton.onClick.AddListener(StartNewSession);
            }

            if (clipTitleInput != null)
            {
                clipTitleInput.onValueChanged.AddListener((val) =>
                {
                    if (currentClip != null && currentClip.metadata != null)
                    {
                        currentClip.metadata.title = val;
                        UpdateClipTitleBadge();
                        if (mediaPoolClipTitleText != null) mediaPoolClipTitleText.text = val;
                        if (v1ClipTitleText != null) v1ClipTitleText.text = val;
                    }
                });
            }

            if (backToMainSceneButton != null)
            {
                backToMainSceneButton.onClick.RemoveAllListeners();
                backToMainSceneButton.onClick.AddListener(ReturnToMainScene);
            }

            if (timelineSlider != null)
            {
                timelineSlider.onValueChanged.AddListener(OnTimelineSliderChanged);

                var trigger = timelineSlider.gameObject.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                if (trigger == null) trigger = timelineSlider.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                trigger.triggers.Clear();

                var entryDown = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
                entryDown.callback.AddListener((data) => {
                    isUserScrubbing = true;
                    wasPlayingBeforeScrub = isPlaying;
                    if (isPlaying) isPlaying = false;
                    UpdateHoverPreview((UnityEngine.EventSystems.PointerEventData)data);
                });
                trigger.triggers.Add(entryDown);

                var entryUp = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
                entryUp.callback.AddListener((data) => {
                    isUserScrubbing = false;
                    if (wasPlayingBeforeScrub && !IsTutorialActive) isPlaying = true;
                    HideHoverPreview();
                });
                trigger.triggers.Add(entryUp);

                var entryEnter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                entryEnter.callback.AddListener((data) => {
                    UpdateHoverPreview((UnityEngine.EventSystems.PointerEventData)data);
                });
                trigger.triggers.Add(entryEnter);

                var entryDrag = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.Drag };
                entryDrag.callback.AddListener((data) => {
                    UpdateHoverPreview((UnityEngine.EventSystems.PointerEventData)data);
                });
                trigger.triggers.Add(entryDrag);

                var entryExit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                entryExit.callback.AddListener((data) => {
                    HideHoverPreview();
                });
                trigger.triggers.Add(entryExit);

                var moveHook = timelineSlider.gameObject.GetComponent<TimelinePointerMoveHook>();
                if (moveHook == null) moveHook = timelineSlider.gameObject.AddComponent<TimelinePointerMoveHook>();
                moveHook.onPointerMove = (ped) => UpdateHoverPreview(ped);
            }

            if (resetCameraButton != null)
            {
                resetCameraButton.onClick.RemoveAllListeners();
                resetCameraButton.onClick.AddListener(ResetCinemaCamera);
            }

            // Interactive 3D Cinema Viewport Orbit & Pan Controls
            if (monitorDisplay != null)
            {
                var trigger = monitorDisplay.gameObject.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                if (trigger == null) trigger = monitorDisplay.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                trigger.triggers.Clear();

                var downEntry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
                downEntry.callback.AddListener((data) =>
                {
                    var ped = (UnityEngine.EventSystems.PointerEventData)data;
                    lastViewportMousePos = ped.position;
                    if (ped.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left)
                    {
                        if (Time.unscaledTime - lastViewportClickTime < 0.35f)
                        {
                            ResetCinemaCamera();
                        }
                        else
                        {
                            isOrbitDragging = true;
                        }
                        lastViewportClickTime = Time.unscaledTime;
                    }
                    else if (ped.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right ||
                             ped.button == UnityEngine.EventSystems.PointerEventData.InputButton.Middle)
                    {
                        isPanDragging = true;
                    }
                });
                trigger.triggers.Add(downEntry);

                var dragEntry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.Drag };
                dragEntry.callback.AddListener((data) =>
                {
                    var ped = (UnityEngine.EventSystems.PointerEventData)data;
                    Vector2 delta = ped.position - lastViewportMousePos;
                    lastViewportMousePos = ped.position;

                    if (isOrbitDragging)
                    {
                        orbitYaw += delta.x * 0.35f;
                        orbitPitch = Mathf.Clamp(orbitPitch - delta.y * 0.35f, -20f, 85f);
                        UpdateCinemaCameraTransform();
                    }
                    else if (isPanDragging && cinemaCamera != null)
                    {
                        Vector3 right = cinemaCamera.transform.right;
                        Vector3 up = cinemaCamera.transform.up;
                        orbitPivot += (-right * delta.x + -up * delta.y) * 0.003f;
                        UpdateCinemaCameraTransform();
                    }
                });
                trigger.triggers.Add(dragEntry);

                var upEntry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
                upEntry.callback.AddListener((data) =>
                {
                    isOrbitDragging = false;
                    isPanDragging = false;
                });
                trigger.triggers.Add(upEntry);

                var scrollEntry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.Scroll };
                scrollEntry.callback.AddListener((data) =>
                {
                    var ped = (UnityEngine.EventSystems.PointerEventData)data;
                    float scroll = ped.scrollDelta.y;
                    if (Mathf.Abs(scroll) > 0.001f)
                    {
                        orbitDistance = Mathf.Clamp(orbitDistance - scroll * 0.35f, 0.6f, 10f);
                        UpdateCinemaCameraTransform();
                    }
                });
                trigger.triggers.Add(scrollEntry);
            }
        }

        public void AutoBindReferencesIfMissing()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Transform ct = canvas.transform;

            if (monitorDisplay == null) monitorDisplay = FindChildComponent<RawImage>(ct, "Video_RawImage");
            if (aspectFitter == null && monitorDisplay != null) aspectFitter = monitorDisplay.GetComponent<AspectRatioFitter>();
            if (placeholderPrompt == null)
            {
                var pt = FindDeepChild(ct, "Placeholder_Prompt");
                if (pt != null) placeholderPrompt = pt.gameObject;
            }

            if (timelineSlider == null) timelineSlider = FindChildComponent<Slider>(ct, "Slider_Timeline");
            if (timelineTrackRect == null) timelineTrackRect = FindChildComponent<RectTransform>(ct, "Track_Background");
            if (timelineTrackRect == null) timelineTrackRect = FindChildComponent<RectTransform>(ct, "Lanes_Container");
            trimRangeHighlight = null;
            if (trimInMarker == null) trimInMarker = FindChildComponent<RectTransform>(ct, "Marker_In");
            if (trimOutMarker == null) trimOutMarker = FindChildComponent<RectTransform>(ct, "Marker_Out");

            if (timecodeText == null) timecodeText = FindChildComponent<TextMeshProUGUI>(ct, "Text_Timecode");
            if (frameText == null) frameText = FindChildComponent<TextMeshProUGUI>(ct, "Text_Frame");
            if (trimInfoText == null) trimInfoText = FindChildComponent<TextMeshProUGUI>(ct, "Text_TrimInfo");
            // Clean up any legacy "LESOCO RESOLVE" header text from existing scene instances
            Transform oldTitleGO = FindDeepChild(ct, "Header_Title");
            if (oldTitleGO != null)
            {
                var tmp = oldTitleGO.GetComponent<TextMeshProUGUI>();
                if (tmp != null && tmp.text.Contains("LESOCO RESOLVE"))
                {
                    Destroy(oldTitleGO.gameObject);
                }
            }

            // Clean up any legacy Inspector tabs (Clip, Motion, Trim)
            Transform oldInspectorTabs = FindDeepChild(ct, "Inspector_Tabs");
            if (oldInspectorTabs != null)
            {
                Destroy(oldInspectorTabs.gameObject);
            }

            // Clean up legacy Bottom_ResolveDock if present in scene instances and extend timeline to bottom
            Transform oldDock = FindDeepChild(ct, "Bottom_ResolveDock");
            if (oldDock != null)
            {
                Destroy(oldDock.gameObject);
            }
            Transform timelineDeck = FindDeepChild(ct, "Lower_TimelineDeck");
            if (timelineDeck != null)
            {
                RectTransform tdr = timelineDeck.GetComponent<RectTransform>();
                if (tdr != null)
                {
                    tdr.anchorMin = new Vector2(0.005f, 0.005f);
                    tdr.anchorMax = new Vector2(0.995f, 0.125f);
                }
            }

            Transform upperDeck = FindDeepChild(ct, "Upper_WorkspaceDeck");
            if (upperDeck != null)
            {
                RectTransform udr = upperDeck.GetComponent<RectTransform>();
                if (udr != null)
                {
                    udr.anchorMin = new Vector2(0.005f, 0.132f);
                    udr.anchorMax = new Vector2(0.995f, 0.952f);
                }
            }

            Transform transportBar = FindDeepChild(ct, "Transport_Bar");
            if (transportBar != null)
            {
                RectTransform tr = transportBar.GetComponent<RectTransform>();
                if (tr != null)
                {
                    tr.anchorMin = new Vector2(0, 0);
                    tr.anchorMax = new Vector2(1, 0);
                    tr.pivot = new Vector2(0.5f, 0);
                    tr.sizeDelta = new Vector2(0, 52);
                    tr.anchoredPosition = Vector2.zero;
                }
            }

            Transform videoMonitor = FindDeepChild(ct, "VideoMonitor");
            if (videoMonitor != null)
            {
                RectTransform mr = videoMonitor.GetComponent<RectTransform>();
                if (mr != null)
                {
                    mr.anchorMin = new Vector2(0, 0);
                    mr.anchorMax = new Vector2(1, 1);
                    mr.offsetMin = new Vector2(0, 56);
                    mr.offsetMax = Vector2.zero;
                }
            }

            // Clean up legacy K1 / A1 mock timeline lanes if present in scene instances
            Transform oldLaneK1 = FindDeepChild(ct, "Lane_K1");
            if (oldLaneK1 != null)
            {
                Destroy(oldLaneK1.gameObject);
            }
            Transform oldLaneA1 = FindDeepChild(ct, "Lane_A1");
            if (oldLaneA1 != null)
            {
                Destroy(oldLaneA1.gameObject);
            }

            // Clean up legacy tool buttons (Selection, Trim, Snapping) except Cut / Razor
            Transform oldToolSelect = FindDeepChild(ct, "Btn_ToolSelect");
            if (oldToolSelect != null) Destroy(oldToolSelect.gameObject);
            Transform oldToolTrim = FindDeepChild(ct, "Btn_ToolTrim");
            if (oldToolTrim != null) Destroy(oldToolTrim.gameObject);
            Transform oldToolSnap = FindDeepChild(ct, "Btn_ToolSnap");
            if (oldToolSnap != null) Destroy(oldToolSnap.gameObject);

            Transform toolsStrip = FindDeepChild(ct, "Tools_Strip");
            if (toolsStrip != null)
            {
                RectTransform tsr = toolsStrip.GetComponent<RectTransform>();
                if (tsr != null) tsr.sizeDelta = new Vector2(295, 26);
            }

            Transform oldCutEnd = FindDeepChild(ct, "Btn_CutEnd");
            if (oldCutEnd != null) Destroy(oldCutEnd.gameObject);

            if (cutButton == null) cutButton = FindChildComponent<Button>(ct, "Btn_Cut");
            if (cutButton == null) cutButton = FindChildComponent<Button>(ct, "Btn_CutStart");
            if (cutButton == null) cutButton = FindChildComponent<Button>(ct, "Btn_ToolRazor");
            if (cutButton != null)
            {
                cutButton.gameObject.name = "Btn_Cut";
                RectTransform rtr = cutButton.GetComponent<RectTransform>();
                if (rtr != null) rtr.sizeDelta = new Vector2(74, 24);
                var img = cutButton.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.ResolveBlueTrack;

                cutButton.onClick.RemoveAllListeners();
                cutButton.onClick.AddListener(CutAtCurrentFrame);
            }
            cutStartButton = null;
            cutEndButton = null;

            if (clipTitleBadgeText == null) clipTitleBadgeText = FindChildComponent<TextMeshProUGUI>(ct, "Text_FileName");
            if (clipTitleBadgeText == null) clipTitleBadgeText = FindChildComponent<TextMeshProUGUI>(ct, "Text_ClipTitle");
            UpdateClipTitleBadge();

            // Ensure Center_ProjectDisplay has no border/outline and is clean
            Transform centerDisplay = FindDeepChild(ct, "Center_ProjectDisplay");
            if (centerDisplay != null)
            {
                var outline = centerDisplay.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.enabled = false;
                    Destroy(outline);
                }
                var img = centerDisplay.GetComponent<Image>();
                if (img != null)
                {
                    img.color = Color.clear;
                }
            }
            statusNotificationText = null;

            if (clipTitleInput == null) clipTitleInput = FindChildComponent<TMP_InputField>(ct, "Input_ClipTitle");
            if (athleteNameInput == null) athleteNameInput = FindChildComponent<TMP_InputField>(ct, "Input_Athlete");
            if (coachNotesInput == null) coachNotesInput = FindChildComponent<TMP_InputField>(ct, "Input_Notes");

            if (playPauseButton == null) playPauseButton = FindChildComponent<Button>(ct, "Btn_PlayPause");
            if (playPauseButtonText == null && playPauseButton != null) playPauseButtonText = playPauseButton.GetComponentInChildren<TextMeshProUGUI>();
            if (stepBackButton == null) stepBackButton = FindChildComponent<Button>(ct, "Btn_StepBack");
            if (stepForwardButton == null) stepForwardButton = FindChildComponent<Button>(ct, "Btn_StepForward");
            if (jumpInButton == null) jumpInButton = FindChildComponent<Button>(ct, "Btn_JumpIn");
            if (jumpOutButton == null) jumpOutButton = FindChildComponent<Button>(ct, "Btn_JumpOut");
            // Stage navigation and auto-detect have moved to Split Screen comparison
            Transform oldPrevStage = FindDeepChild(ct, "Btn_PrevStage") ?? FindDeepChild(ct, "Btn_JumpPrevStage");
            if (oldPrevStage != null) { if (Application.isPlaying) Destroy(oldPrevStage.gameObject); else DestroyImmediate(oldPrevStage.gameObject); }
            prevStageButton = null;

            Transform oldNextStage = FindDeepChild(ct, "Btn_NextStage") ?? FindDeepChild(ct, "Btn_JumpNextStage");
            if (oldNextStage != null) { if (Application.isPlaying) Destroy(oldNextStage.gameObject); else DestroyImmediate(oldNextStage.gameObject); }
            nextStageButton = null;

            Transform oldMarkIn = FindDeepChild(ct, "Btn_MarkIn");
            if (oldMarkIn != null) Destroy(oldMarkIn.gameObject);
            markInButton = null;

            Transform oldMarkOut = FindDeepChild(ct, "Btn_MarkOut");
            if (oldMarkOut != null) Destroy(oldMarkOut.gameObject);
            markOutButton = null;
            if (resetTrimButton == null) resetTrimButton = FindChildComponent<Button>(ct, "Btn_ResetTrim");
            if (resetTrimButton == null) resetTrimButton = FindChildComponent<Button>(ct, "Btn_ResetTrim_Toolbar");
            if (resetTrimButton == null) resetTrimButton = FindChildComponent<Button>(ct, "Btn_ResetTrim_Inspector");
            if (resetTrimButton != null)
            {
                resetTrimButton.onClick.RemoveAllListeners();
                resetTrimButton.onClick.AddListener(ResetTrim);
            }

            Button toolbarResetBtn = FindChildComponent<Button>(ct, "Btn_ResetTrim_Toolbar");
            if (toolbarResetBtn != null && toolbarResetBtn != resetTrimButton)
            {
                toolbarResetBtn.onClick.RemoveAllListeners();
                toolbarResetBtn.onClick.AddListener(ResetTrim);
            }

            Transform oldAutoDetect = FindDeepChild(ct, "Btn_AutoDetectStages") ?? FindDeepChild(ct, "Btn_AutoDetectStages_Toolbar");
            if (oldAutoDetect != null) { if (Application.isPlaying) Destroy(oldAutoDetect.gameObject); else DestroyImmediate(oldAutoDetect.gameObject); }
            autoDetectStagesButton = null;
            if (loopTrimToggle == null) loopTrimToggle = FindChildComponent<UnityEngine.UI.Toggle>(ct, "Toggle_LoopTrim");

            if (speedQuarterBtn == null) speedQuarterBtn = FindChildComponent<Button>(ct, "Btn_025x");
            if (speedHalfBtn == null) speedHalfBtn = FindChildComponent<Button>(ct, "Btn_05x");
            if (speedNormalBtn == null) speedNormalBtn = FindChildComponent<Button>(ct, "Btn_1x");
            if (speedDoubleBtn == null) speedDoubleBtn = FindChildComponent<Button>(ct, "Btn_2x");

            if (openLscFileButton == null) openLscFileButton = FindChildComponent<Button>(ct, "Btn_OpenClip_Pool");
            if (openLscFileButton != null)
            {
                openLscFileButton.onClick.RemoveAllListeners();
                openLscFileButton.onClick.AddListener(PromptOpenLscClip);
            }
            if (newSessionButton == null) newSessionButton = FindChildComponent<Button>(ct, "Btn_ResetSession_Pool");
            if (newSessionButton == null) newSessionButton = FindChildComponent<Button>(ct, "Btn_NewSession");
            if (newSessionButton != null)
            {
                newSessionButton.onClick.RemoveAllListeners();
                newSessionButton.onClick.AddListener(StartNewSession);
            }
            Button resetPoolBtn = FindChildComponent<Button>(ct, "Btn_ResetSession_Pool");
            if (resetPoolBtn != null)
            {
                resetPoolBtn.onClick.RemoveAllListeners();
                resetPoolBtn.onClick.AddListener(StartNewSession);
            }
            if (importSessionMotionButton == null) importSessionMotionButton = FindChildComponent<Button>(ct, "Btn_ImportSessionMotion");
            if (resetCameraButton == null) resetCameraButton = FindChildComponent<Button>(ct, "Btn_ResetCamera");
            if (saveTrimmedLscButton == null) saveTrimmedLscButton = FindChildComponent<Button>(ct, "Btn_SaveTrim_Inspector");
            if (saveTrimmedLscButton == null) saveTrimmedLscButton = FindChildComponent<Button>(ct, "Btn_SaveTrim");
            if (saveTrimmedToComputerButton == null) saveTrimmedToComputerButton = FindChildComponent<Button>(ct, "Btn_SaveTrimToComputer_Inspector");
            if (backToMainSceneButton == null) backToMainSceneButton = FindChildComponent<Button>(ct, "Btn_BackToMain");
            if (guideButton == null) guideButton = FindChildComponent<Button>(ct, "Btn_Guide");
            if (guideButton != null)
            {
                guideButton.onClick.RemoveAllListeners();
                guideButton.onClick.AddListener(ToggleGuideOverlay);
            }

            if (cinemaCamera == null)
            {
                GameObject camGO = GameObject.Find("Cinema_3DCamera");
                if (camGO != null) cinemaCamera = camGO.GetComponent<Camera>();
            }
            if (avatarAnimator == null)
            {
                FindAvatarInSceneIfMissing();
            }


            Button cardBtn = FindChildComponent<Button>(ct, "Card_ActiveClip");
            if (cardBtn != null)
            {
                cardBtn.onClick.RemoveAllListeners();
                cardBtn.onClick.AddListener(() =>
                {
                    if (currentClip == null || currentClip.frames == null || currentClip.frames.Count == 0)
                        ImportFromPreviousScreen();
                    else
                        SeekToFrame(0);
                });
            }

            // Hide / disable any legacy sample buttons or demo cards if still present
            Transform oldSampleBtn = FindDeepChild(ct, "Btn_SampleLSC");
            if (oldSampleBtn != null) oldSampleBtn.gameObject.SetActive(false);
            Transform oldSampleCard = FindDeepChild(ct, "Card_SampleClip");
            if (oldSampleCard != null) oldSampleCard.gameObject.SetActive(false);
            Transform oldSamplePoolBtn = FindDeepChild(ct, "Btn_SampleClip_Pool");
            if (oldSamplePoolBtn != null) oldSamplePoolBtn.gameObject.SetActive(false);

            // Remove 2D skeleton and 3D avatar mode toggles (viewport is dedicated 3D athlete)
            Transform oldSkelBtn = FindDeepChild(ct, "Btn_ModeSkeleton2D");
            if (oldSkelBtn != null) Destroy(oldSkelBtn.gameObject);
            Transform oldAvatarBtn = FindDeepChild(ct, "Btn_ModeAvatar3D");
            if (oldAvatarBtn != null) Destroy(oldAvatarBtn.gameObject);

            // Remove top navbar timecode counter plate (Picture 1)
            Transform oldTimecodePlate = FindDeepChild(ct, "Plate_Timecode");
            if (oldTimecodePlate != null) Destroy(oldTimecodePlate.gameObject);

            // Remove top navbar status text and open LSC button if present
            Transform oldStatusText = FindDeepChild(ct, "Text_Status");
            if (oldStatusText != null) Destroy(oldStatusText.gameObject);
            Transform oldOpenLscBtn = FindDeepChild(ct, "Btn_OpenLSC");
            if (oldOpenLscBtn != null) Destroy(oldOpenLscBtn.gameObject);

            // Remove top navbar workspace tabs (MEDIA POOL, TIMELINE, INSPECTOR)
            Transform oldTabs = FindDeepChild(ct, "Tabs_Workspace");
            if (oldTabs != null) Destroy(oldTabs.gameObject);

            // Remove Fairlight audio meter bar
            Transform oldMixer = FindDeepChild(ct, "Fairlight_Mixer");
            if (oldMixer != null) Destroy(oldMixer.gameObject);

            // Remove Track Headers (V1 MOTION, K1 KINEMATICS, A1 TELEMETRY)
            Transform oldTrackHeaders = FindDeepChild(ct, "Track_Headers");
            if (oldTrackHeaders != null) Destroy(oldTrackHeaders.gameObject);

            // Remove Trim_Highlight (the big blue/cyan overlay flooding the timeline)
            Transform oldTrimHL = FindDeepChild(ct, "Trim_Highlight");
            if (oldTrimHL != null) Destroy(oldTrimHL.gameObject);
            trimRangeHighlight = null;

            Transform workArea = FindDeepChild(ct, "Timeline_Work_Area");
            if (workArea != null)
            {
                RectTransform laRect = workArea.GetComponent<RectTransform>();
                if (laRect != null)
                {
                    laRect.offsetMin = Vector2.zero;
                    laRect.offsetMax = Vector2.zero;
                }
            }

            Transform oldNavNewSession = FindDeepChild(ct, "Btn_NewSession");
            if (oldNavNewSession != null) Destroy(oldNavNewSession.gameObject);
            Transform oldNavSaveTrim = FindDeepChild(ct, "Btn_SaveTrim");
            if (oldNavSaveTrim != null) Destroy(oldNavSaveTrim.gameObject);

            ApplyEditorIcons(ct);

            Transform navRight = FindDeepChild(ct, "Right_Actions");
            if (navRight != null)
            {
                RectTransform rRect = navRight.GetComponent<RectTransform>();
                if (rRect != null) rRect.sizeDelta = new Vector2(96, 36);
            }

            // DaVinci Resolve elements
            if (playheadLine == null) playheadLine = FindChildComponent<RectTransform>(ct, "Line_Playhead");
            if (playheadCursor == null) playheadCursor = FindChildComponent<RectTransform>(ct, "Cursor_Playhead");
            // Dimmed masks for trimmed-off sections (Head & Tail)
            Transform blockV1T = FindDeepChild(ct, "Block_Track_V1");
            EnsureTrimDimOverlays(blockV1T);
            if (davinciTimecodeText == null) davinciTimecodeText = FindChildComponent<TextMeshProUGUI>(ct, "Text_DavinciTimecode");
            if (monitorOverlayText == null) monitorOverlayText = FindChildComponent<TextMeshProUGUI>(ct, "Text_MonitorOverlay");
            if (monitorOverlayText != null && monitorOverlayText.text.Contains("01:00:00"))
            {
                monitorOverlayText.text = "● 0.00s";
            }
            AlignMonitorOverlayWithResetButton();
            if (timecodeText != null && timecodeText.text.Contains("01:00:00"))
            {
                timecodeText.text = "0.00s";
            }
            if (mediaPoolClipTitleText == null) mediaPoolClipTitleText = FindChildComponent<TextMeshProUGUI>(ct, "Text_PoolClipTitle");
            if (mediaPoolClipInfoText == null) mediaPoolClipInfoText = FindChildComponent<TextMeshProUGUI>(ct, "Text_PoolClipInfo");
            if (inspectorDurationText == null) inspectorDurationText = FindChildComponent<TextMeshProUGUI>(ct, "Text_InspectorDuration");
            if (inspectorFpsText == null) inspectorFpsText = FindChildComponent<TextMeshProUGUI>(ct, "Text_InspectorFps");
            if (inspectorSensorsText == null) inspectorSensorsText = FindChildComponent<TextMeshProUGUI>(ct, "Text_InspectorSensors");
            if (inspectorTrimInText == null) inspectorTrimInText = FindChildComponent<TextMeshProUGUI>(ct, "Text_InspectorTrimIn");
            if (inspectorTrimOutText == null) inspectorTrimOutText = FindChildComponent<TextMeshProUGUI>(ct, "Text_InspectorTrimOut");
            if (v1ClipTitleText == null) v1ClipTitleText = FindChildComponent<TextMeshProUGUI>(ct, "Text_V1ClipTitle");
            vuMeterBarL = null;
            vuMeterBarR = null;

            // Loading screen overlay
            if (loadingScreenOverlay == null)
            {
                Transform loadT = FindDeepChild(ct, "Loading_Screen_Overlay");
                if (loadT != null)
                {
                    loadingScreenOverlay = loadT.gameObject;
                    BindLoadingScreenReferences(loadT);
                }
            }

            // Disable keyboard navigation on all UI buttons, toggles, and sliders so Space bar is dedicated to motion playback
            Selectable[] selectables = ct.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                var s = selectables[i];
                if (s is TMP_InputField || s is UnityEngine.UI.InputField) continue;
                var nav = s.navigation;
                nav.mode = Navigation.Mode.None;
                s.navigation = nav;
            }

            // Timeline Filmstrip Thumbnails & Hover Preview
            if (blockV1T == null) blockV1T = FindDeepChild(ct, "Block_Track_V1");
            if (blockV1T != null)
            {
                EnsureFilmstripSlots(blockV1T);
            }

            // Setup Interactive Draggable Red Playhead & Trim Markers
            Transform lanesAreaT = timelineTrackRect != null ? (timelineTrackRect.parent as RectTransform ?? timelineTrackRect) : FindDeepChild(ct, "Timeline_Work_Area");
            if (lanesAreaT != null)
            {
                if (timelineSlider != null)
                {
                    Image sImg = timelineSlider.GetComponent<Image>();
                    if (sImg == null) sImg = timelineSlider.gameObject.AddComponent<Image>();
                    sImg.color = Color.clear;
                    sImg.raycastTarget = true;
                    timelineSlider.transform.SetAsLastSibling();
                }

                if (playheadLine != null)
                {
                    if (playheadLine.parent != lanesAreaT) playheadLine.SetParent(lanesAreaT, false);
                    playheadLine.SetAsLastSibling();
                }

                if (playheadCursor != null)
                {
                    if (playheadCursor.parent != lanesAreaT) playheadCursor.SetParent(lanesAreaT, false);
                    playheadCursor.SetAsLastSibling();
                }

                SetupPlayheadMarkerVisuals(playheadCursor, playheadLine);
                SetupPlayheadMarkerEvents(playheadCursor, playheadLine);

                if (trimInMarker == null) trimInMarker = FindChildComponent<RectTransform>(ct, "Marker_In");
                if (trimOutMarker == null) trimOutMarker = FindChildComponent<RectTransform>(ct, "Marker_Out");

                if (trimInMarker != null)
                {
                    if (trimInMarker.parent != lanesAreaT) trimInMarker.SetParent(lanesAreaT, false);
                    trimInMarker.SetAsLastSibling();
                    SetupTrimMarkerVisuals(trimInMarker, true);
                    SetupTrimMarkerEvents(trimInMarker, true);
                }

                if (trimOutMarker != null)
                {
                    if (trimOutMarker.parent != lanesAreaT) trimOutMarker.SetParent(lanesAreaT, false);
                    trimOutMarker.SetAsLastSibling();
                    SetupTrimMarkerVisuals(trimOutMarker, false);
                    SetupTrimMarkerEvents(trimOutMarker, false);
                }
            }

            EnsureHoverPreviewCard(ct);
            if (hoverPreviewCard != null)
            {
                hoverPreviewCard.transform.SetAsLastSibling();
            }

            if (HasClipLoaded && (generatedThumbnailTextures == null || generatedThumbnailTextures.Count == 0))
            {
                GenerateTimelineThumbnails();
            }

            // Sync 3D character model visibility with motion state
            UpdateAvatarVisibility();

            SetupTooltips();
        }

        /// <summary>
        /// Registers comprehensive tooltips for all interactive controls in the Video Editor.
        /// </summary>
        public void SetupTooltips()
        {
            // Navigation & Session
            TooltipTrigger.SetTooltip(backToMainSceneButton, "<b>◀ Return to Coach Session</b>\nResumes active coaching session with edited motion intact.");
            TooltipTrigger.SetTooltip(newSessionButton, "<b>Start New Session</b>\nClears active motion and resets timeline for a new recording.");
            TooltipTrigger.SetTooltip(importSessionMotionButton, "<b>Import Session Motion</b>\nLoads active drill attempt or benchmark from your coach session.");
            TooltipTrigger.SetTooltip(openLscFileButton, "<b>＋ Browse .lsc File...</b>\nOpens Windows file dialog to load an existing .lsc motion clip from disk.");
            TooltipTrigger.SetTooltip(saveTrimmedLscButton, "<b>Save Trimmed .LSC</b>\nTrims the motion to your selected range in the editor & active session without saving to your computer.");
            TooltipTrigger.SetTooltip(saveTrimmedToComputerButton, "<b>Save Trimmed .LSC to Computer</b>\nOpens file explorer to save trimmed .lsc to any folder on your PC.");
            TooltipTrigger.SetTooltip(guideButton, "<b>Interactive Tutorial & Shortcuts (F1)</b>\nLaunch the interactive feature walkthrough, keyboard shortcuts cheat sheet, and editing tips.");
            TooltipTrigger.SetTooltip(resetCameraButton, "<b>Reset 3D View</b>\nResets cinema camera angle and distance to focus on the 3D athlete.");

            // Transport & Playback
            TooltipTrigger.SetTooltip(playPauseButton, "<b>Play / Pause (Space)</b>\nStarts or stops motion playback.");
            TooltipTrigger.SetTooltip(stepBackButton, "<b>Step Backward (Left Arrow)</b>\nSteps back 1 frame in the motion sequence.");
            TooltipTrigger.SetTooltip(stepForwardButton, "<b>Step Forward (Right Arrow)</b>\nSteps forward 1 frame in the motion sequence.");
            TooltipTrigger.SetTooltip(jumpInButton, "<b>First Frame (Home / I)</b>\nJumps playhead to the first frame or Cut In marker.");
            TooltipTrigger.SetTooltip(jumpOutButton, "<b>Last Frame (End / O)</b>\nJumps playhead to the last frame or Cut Out marker.");
            TooltipTrigger.SetTooltip(prevStageButton, "<b>Previous Stage Motion (Page Up / Shift+Left)</b>\nJumps playhead backward to the first frame of the previous detected stage motion (Run, Preparation, Kick, Follow-Through).");
            TooltipTrigger.SetTooltip(nextStageButton, "<b>Next Stage Motion (Page Down / Shift+Right)</b>\nJumps playhead forward to the first frame of the next detected stage motion (Run, Preparation, Kick, Follow-Through).");

            // Trimming & Cut
            TooltipTrigger.SetTooltip(cutButton, "<b>Cut / Trim Marker (I / O)</b>\nSets Cut In marker (or Cut Out marker) at current playhead frame.");
            TooltipTrigger.SetTooltip(cutStartButton, "<b>Cut In (I)</b>\nSets trim start marker at the current playhead frame.");
            TooltipTrigger.SetTooltip(cutEndButton, "<b>Cut Out (O)</b>\nSets trim end marker at the current playhead frame.");
            TooltipTrigger.SetTooltip(markInButton, "<b>Mark In (I)</b>\nSets Cut In marker at current frame.");
            TooltipTrigger.SetTooltip(markOutButton, "<b>Mark Out (O)</b>\nSets Cut Out marker at current frame.");
            TooltipTrigger.SetTooltip(resetTrimButton, "<b>Reset Trim Range</b>\nRestores Cut In and Out markers to cover the entire clip.");
            TooltipTrigger.SetTooltip(autoDetectStagesButton, "<b>Auto Detect 4 Motion Stages</b>\nBiomechanically detects all 4 motion stages:\n• 🔴 <color=#FF5555><b>Run-Up</b></color>: Gait cycles & approach drive\n• 🟡 <color=#FFD13B><b>Preparation</b></color>: Knee flexion backswing & plant stability\n• 🟢 <color=#33E066><b>Kick</b></color>: Ball strike speed & forward knee snap\n• 🔵 <color=#60A5FA><b>Follow-Through</b></color>: Post-strike apex elevation & deceleration\nHighlights all detected phases across the timeline in RED, YELLOW, GREEN, and BLUE.");
            TooltipTrigger.SetTooltip(loopTrimToggle, "<b>Loop Playback (L)</b>\nToggles continuous looping of the trimmed motion range.");

            // Playback Speed
            TooltipTrigger.SetTooltip(speedQuarterBtn, "<b>0.25x Slow-Mo</b>\nPlays motion at 25% speed for slow-motion kinematics analysis.");
            TooltipTrigger.SetTooltip(speedHalfBtn, "<b>0.5x Half Speed</b>\nPlays motion at 50% speed.");
            TooltipTrigger.SetTooltip(speedNormalBtn, "<b>1.0x Normal Speed</b>\nPlays motion at real-time recording speed (100%).");
            TooltipTrigger.SetTooltip(speedDoubleBtn, "<b>2.0x Double Speed</b>\nPlays motion at 200% speed for fast preview.");

            // Scrubber & Markers
            TooltipTrigger.SetTooltip(timelineSlider, "<b>Timeline Scrubber</b>\nClick or drag to scrub playhead through motion frames.");
            TooltipTrigger.SetTooltip(trimInMarker, "<b>Cut In Marker</b>\nDrag left/right to adjust clip start frame (Shortcut: I).");
            TooltipTrigger.SetTooltip(trimOutMarker, "<b>Cut Out Marker</b>\nDrag left/right to adjust clip end frame (Shortcut: O).");

            // Metadata Fields
            TooltipTrigger.SetTooltip(clipTitleInput, "<b>Clip Title</b>\nEdit motion clip title stored in metadata.");
            TooltipTrigger.SetTooltip(athleteNameInput, "<b>Athlete Name</b>\nName of the athlete performing this motion drill.");
            TooltipTrigger.SetTooltip(coachNotesInput, "<b>Coach Feedback Notes</b>\nCoaching feedback and observation notes for this clip.");

            // 3D Viewport
            TooltipTrigger.SetTooltip(monitorDisplay, "<b>3D Viewport Controls</b>\n• Left Click Drag: Orbit Camera\n• Right/Middle Drag: Pan\n• Mouse Scroll: Zoom In/Out\n• Double Click: Reset Camera");
        }

        /// <summary>
        /// Vertically centers the monitor timer overlay (top-right) on the same row as the RESET VIEW button (top-left).
        /// </summary>
        private void AlignMonitorOverlayWithResetButton()
        {
            if (monitorOverlayText == null) return;
            RectTransform ovRect = monitorOverlayText.rectTransform;
            if (ovRect.parent == null) return;

            float centerY = -23f; // Default: matches Bar_ViewportControls (top inset 10, height 26)
            if (resetCameraButton != null)
            {
                RectTransform btnRect = resetCameraButton.transform as RectTransform;
                RectTransform parentRect = ovRect.parent as RectTransform;
                if (btnRect != null && parentRect != null)
                {
                    Vector3 worldCenter = btnRect.TransformPoint(btnRect.rect.center);
                    Vector3 local = parentRect.InverseTransformPoint(worldCenter);
                    float topEdge = parentRect.rect.yMax;
                    float candidate = local.y - topEdge;
                    if (candidate < -1f && candidate > -200f) centerY = candidate;
                }
            }

            ovRect.anchorMin = ovRect.anchorMax = Vector2.one;
            ovRect.pivot = new Vector2(1f, 0.5f);
            ovRect.anchoredPosition = new Vector2(-14f, centerY);
            monitorOverlayText.alignment = TextAlignmentOptions.MidlineRight;
        }

        private T FindChildComponent<T>(Transform root, string childName) where T : Component
        {
            if (root == null) return null;
            Transform found = FindDeepChild(root, childName);
            return found != null ? found.GetComponent<T>() : null;
        }

        private Transform FindDeepChild(Transform parent, string childName)
        {
            if (parent.name == childName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName) return child;
                Transform result = FindDeepChild(child, childName);
                if (result != null) return result;
            }
            return null;
        }

        #endregion

        #region .LSC Loading & Preparation

        /// <summary>
        /// Automatically imports motion from the previous session if one was recorded or active.
        /// </summary>
        public void TryAutoImportMotionFromPreviousScreen()
        {
            if (ActiveSessionClip != null && ActiveSessionClip.HasMotionFrames(1))
            {
                ImportFromPreviousScreen();
                return;
            }

            string handoff = PlayerPrefs.GetString(PREF_KEY_SESSION_CLIP_PATH, "");
            if (!string.IsNullOrEmpty(handoff) && File.Exists(handoff))
            {
                ImportFromPreviousScreen();
                return;
            }
        }

        /// <summary>
        /// Imports motion from the previous coach session into the Media Pool and timeline.
        /// Checks in-memory session clips, persisted session handoff files, and recent recordings.
        /// </summary>
        public bool ImportFromPreviousScreen()
        {
            // 1. In-memory captured session clip
            if (ActiveSessionClip != null && ActiveSessionClip.HasMotionFrames(1))
            {
                loadedFilePath = (!string.IsNullOrEmpty(ActiveSessionClipPath) && !ActiveSessionClipPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) 
                    ? ActiveSessionClipPath 
                    : "";
                hasTrimmedClipInEditor = false;
                
                isImportingSessionHandoff = true;
                try
                {
                    InitializeWithClip(ActiveSessionClip);
                }
                finally
                {
                    isImportingSessionHandoff = false;
                }
                ShowNotification($"✓ Imported Motion from Previous Screen: '{ActiveSessionClip.metadata?.title}' ({TotalFrames} frames @ {NativeFPS:F0} FPS)", 4.5f);
                return true;
            }

            // 2. Persisted handoff file path
            string handoffPath = PlayerPrefs.GetString(PREF_KEY_SESSION_CLIP_PATH, "");
            if (!string.IsNullOrEmpty(handoffPath) && File.Exists(handoffPath))
            {
                isImportingSessionHandoff = true;
                try
                {
                    if (LoadLscClip(handoffPath))
                    {
                        if (handoffPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                        {
                            loadedFilePath = "";
                        }
                        ShowNotification($"✓ Imported Previous Screen Motion: '{currentClip?.metadata?.title}' ({TotalFrames} frames)", 4.5f);
                        return true;
                    }
                }
                finally
                {
                    isImportingSessionHandoff = false;
                }
            }

            ShowNotification("No active motion recording found in current session. Record a session first or click '＋ BROWSE .LSC FILE...'.", 4f);
            return false;
        }

        /// <summary>
        /// Prompts the user to pick an `.lsc` motion clip file using the native OS file dialog.
        /// Strictly filters for `.lsc` format only.
        /// </summary>
        public void PromptOpenLscClip()
        {
            if (isFileDialogOpen || (Time.unscaledTime - lastFileDialogTime) < 0.4f)
            {
                return;
            }
            isFileDialogOpen = true;
            lastFileDialogTime = Time.unscaledTime;

            try
            {
                string defaultDir = MotionSerializer.GetDefaultDirectory();
                string selectedPath = FileDialogHelper.OpenFile(
                    "Open LeSoCo Motion Clip (.lsc)",
                    defaultDir,
                    "lsc",
                    "LeSoCo Motion Clip (*.lsc)"
                );

                if (string.IsNullOrEmpty(selectedPath)) return;

                // Strict extension validation
                if (!selectedPath.EndsWith(SUPPORTED_EXTENSION, StringComparison.OrdinalIgnoreCase))
                {
                    ShowNotification("Error: Unsupported format. The editor only supports .lsc motion clips.", 5f);
                    return;
                }

                LoadLscClip(selectedPath);
            }
            finally
            {
                isFileDialogOpen = false;
                lastFileDialogTime = Time.unscaledTime;
            }
        }

        /// <summary>
        /// Loads an `.lsc` clip from disk, validates its motion tracks, and prepares it for editing.
        /// </summary>
        public bool LoadLscClip(string filePath)
        {
            if (!File.Exists(filePath))
            {
                ShowNotification($"File not found: {Path.GetFileName(filePath)}", 4f);
                return false;
            }

            if (!filePath.EndsWith(SUPPORTED_EXTENSION, StringComparison.OrdinalIgnoreCase))
            {
                ShowNotification("Invalid format. Only .lsc clips are supported.", 4f);
                return false;
            }

            ShowNotification($"Loading .lsc clip: {Path.GetFileName(filePath)}...", 2f);

            LeSoCoClip loadedClip = MotionSerializer.LoadClipFromFile(filePath);
            if (loadedClip == null || !loadedClip.HasMotionFrames(1))
            {
                ShowNotification("Failed to load .lsc clip: File contains no recorded motion frames.", 5f);
                return false;
            }

            loadedFilePath = filePath;
            hasTrimmedClipInEditor = false;
            InitializeWithClip(loadedClip);
            ShowNotification($"Loaded .lsc clip: '{loadedClip.metadata?.title}' ({TotalFrames} frames @ {NativeFPS:F0} FPS)", 4f);
            return true;
        }

        /// <summary>
        /// Generates and loads an in-memory sample soccer kick drill clip (.lsc)
        /// so users can test scrubbing, trimming, and saving immediately.
        /// </summary>
        public void LoadSampleDemoClip()
        {
            ShowNotification("Generating sample .lsc soccer kick clip...", 2f);
            LeSoCoClip demoClip = CreateSampleSoccerDrillClip();
            loadedFilePath = Path.Combine(MotionSerializer.GetDefaultDirectory(), "Sample_Instep_Kick.lsc");
            hasTrimmedClipInEditor = false;
            InitializeWithClip(demoClip);
            ShowNotification($"Loaded Sample .LSC Clip: 180 frames @ 60 FPS. Ready to trim!", 4f);
        }

        public string GetFormattedClipTitle()
        {
            if (!HasClipLoaded) return "No .lsc clip loaded";

            string fileName = !string.IsNullOrEmpty(loadedFilePath) ? Path.GetFileName(loadedFilePath) : "";
            string title = currentClip?.metadata?.title;
            string baseName = !string.IsNullOrEmpty(fileName) ? fileName : (!string.IsNullOrEmpty(title) ? title : "Motion_Clip.lsc");

            if (TotalFrames > 0)
            {
                return $"{baseName} ({TotalFrames}f)";
            }
            return baseName;
        }

        public void UpdateClipTitleBadge()
        {
            if (clipTitleBadgeText != null)
            {
                clipTitleBadgeText.text = GetFormattedClipTitle();
            }
        }

        /// <summary>
        /// Loads and initializes the Video Editor with an in-memory .lsc clip.
        /// </summary>
        public void LoadClip(LeSoCoClip clip)
        {
            hasTrimmedClipInEditor = false;
            InitializeWithClip(clip);
        }

        public void InitializeWithClip(LeSoCoClip clip)
        {
            currentClip = clip;
            currentClip.EnsureV13Format();

            runtimeFrames = currentClip.ToRuntimeFrames(useRaw: false);
            rawRuntimeFrames = currentClip.ToRuntimeFrames(useRaw: true);

            if (runtimeFrames == null || runtimeFrames.Count == 0)
            {
                ShowNotification("Error: .lsc clip has no valid motion frames.", 4f);
                return;
            }

            // Sync metadata into input fields
            if (clipTitleInput != null)
                clipTitleInput.text = !string.IsNullOrEmpty(currentClip.metadata?.title) ? currentClip.metadata.title : "Motion_Clip";

            if (athleteNameInput != null)
                athleteNameInput.text = !string.IsNullOrEmpty(currentClip.metadata?.athleteName) ? currentClip.metadata.athleteName : "Athlete";

            if (coachNotesInput != null)
                coachNotesInput.text = !string.IsNullOrEmpty(currentClip.metadata?.polishNotes) ? currentClip.metadata.polishNotes : "";

            UpdateClipTitleBadge();

            // Sync DaVinci Resolve panels
            if (mediaPoolClipTitleText != null)
                mediaPoolClipTitleText.text = !string.IsNullOrEmpty(currentClip.metadata?.title) ? currentClip.metadata.title : Path.GetFileNameWithoutExtension(loadedFilePath);

            if (mediaPoolClipInfoText != null)
                mediaPoolClipInfoText.text = $"{TotalFrames}f • {(TotalFrames / NativeFPS):F2}s • {NativeFPS:F0} FPS";

            if (v1ClipTitleText != null)
                v1ClipTitleText.text = !string.IsNullOrEmpty(loadedFilePath) ? Path.GetFileName(loadedFilePath) : (currentClip.metadata?.title ?? "Clip.lsc");

            if (inspectorFpsText != null)
                inspectorFpsText.text = $"FPS: {NativeFPS:F1} Native";

            if (inspectorSensorsText != null)
                inspectorSensorsText.text = $"Sensors: {currentClip.metadata?.sensorCount ?? 12} IMUs ({currentClip.metadata?.sensorMode ?? "mocopi"})";

            // Default trim range spans the full clip
            trimInFrame = 0;
            trimOutFrame = runtimeFrames.Count - 1;
            hasCutStart = false;
            hasUserSavedTrimmedClip = false;
            savedTrimmedClip = null;
            savedTrimmedClipPath = "";
            hasDetectedRunSegment = false;
            detectedRunStartFrame = 0;
            detectedRunEndFrame = 0;
            hasDetectedPrepSegment = false;
            detectedPrepStartFrame = 0;
            detectedPrepEndFrame = 0;
            hasDetectedKickSegment = false;
            detectedKickStartFrame = 0;
            detectedKickEndFrame = 0;
            hasDetectedFollowSegment = false;
            detectedFollowStartFrame = 0;
            detectedFollowEndFrame = 0;
            hasUserTriggeredAutoDetect = false;
            TryRestoreSplitScreenAutoDetectForClip(clip);
            currentFrame = 0;
            floatFrameIndex = 0f;
            isPlaying = false;

            if (timelineSlider != null)
            {
                timelineSlider.minValue = 0;
                timelineSlider.maxValue = Mathf.Max(1, runtimeFrames.Count - 1);
                timelineSlider.value = 0;
            }

            if (placeholderPrompt != null)
            {
                placeholderPrompt.SetActive(false);
            }

            if (monitorDisplay != null && cinemaRenderTexture != null)
            {
                monitorDisplay.texture = cinemaRenderTexture;
                monitorDisplay.color = Color.white;
            }

            UpdateControlsInteractable(true);
            SetPlaybackSpeed(1.0f);
            UpdateTrimVisuals();
            UpdateMetricsReadouts();
            UpdatePlayPauseButtonVisuals(false);

            // Show 3D character avatar now that motion is loaded
            UpdateAvatarVisibility();

            // Display first frame
            EvaluateFrame(0);

            // Generate timeline filmstrip thumbnails for the loaded motion
            GenerateTimelineThumbnails();

            // Rebuild any existing keypose markers in the loaded clip
            RebuildTimelinePoseMarkers();
        }

        /// <summary>
        /// Clears the currently loaded motion clip, resets the Pelé 3D avatar to rest pose,
        /// resets timeline, timecode, and markers to clean default state, and wipes any session handoffs.
        /// </summary>
        public void StartNewSession()
        {
            if (isPlaying) PauseClip();

            // Clear loaded clip and motion frames
            currentClip = null;
            runtimeFrames = null;
            rawRuntimeFrames = null;
            loadedFilePath = "";
            hasTrimmedClipInEditor = false;
            hasUserSavedTrimmedClip = false;
            savedTrimmedClip = null;
            savedTrimmedClipPath = "";
            currentFrame = 0;
            floatFrameIndex = 0f;
            trimInFrame = 0;
            trimOutFrame = 0;
            hasCutStart = false;
            hasDetectedRunSegment = false;
            detectedRunStartFrame = 0;
            detectedRunEndFrame = 0;
            hasDetectedPrepSegment = false;
            detectedPrepStartFrame = 0;
            detectedPrepEndFrame = 0;
            hasDetectedKickSegment = false;
            detectedKickStartFrame = 0;
            detectedKickEndFrame = 0;
            hasDetectedFollowSegment = false;
            detectedFollowStartFrame = 0;
            detectedFollowEndFrame = 0;
            hasUserTriggeredAutoDetect = false;
            ClearTimelineThumbnails();
            RebuildTimelinePoseMarkers();

            // Clear session handoff data
            ClearActiveSessionHandoff();
            LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearSessionHandoff();

            // Reset 3D athlete character back to bind pose and hide until next motion
            ResetCharacterToDefaultPose();
            UpdateAvatarVisibility();

            // Reset slider and transport controls
            if (timelineSlider != null)
            {
                timelineSlider.minValue = 0;
                timelineSlider.maxValue = 0;
                timelineSlider.SetValueWithoutNotify(0);
            }
            UpdateControlsInteractable(false);

            if (placeholderPrompt != null)
            {
                placeholderPrompt.SetActive(true);
            }

            // Reset UI text and badges
            if (clipTitleBadgeText != null) clipTitleBadgeText.text = "No .lsc clip loaded";
            if (mediaPoolClipTitleText != null) mediaPoolClipTitleText.text = "No clip loaded";
            if (mediaPoolClipInfoText != null) mediaPoolClipInfoText.text = "0 frames • 0.00s • 60 FPS";
            if (v1ClipTitleText != null) v1ClipTitleText.text = "No clip loaded";
            if (clipTitleInput != null) clipTitleInput.text = "";
            if (athleteNameInput != null) athleteNameInput.text = "";
            if (coachNotesInput != null) coachNotesInput.text = "";

            // Reset trim markers and dimension masks
            UpdateTrimVisuals();

            // Reset metrics (timecode, overlay, frames)
            UpdateMetricsReadouts();

            ShowNotification("Started new session: Motion and timeline reset.", 3.5f);
        }

        public void ResetCharacterToDefaultPose()
        {
            if (avatarAnimator != null)
            {
                avatarAnimator.Rebind();
                avatarAnimator.Update(0f);

                Transform hips = avatarAnimator.GetBoneTransform(HumanBodyBones.Hips);
                if (hips != null)
                {
                    hips.localPosition = new Vector3(0f, 0.95f, 0f);
                    hips.localRotation = Quaternion.identity;
                    EnforceGroundContact(avatarAnimator, hips);
                }
            }

            if (avatarInstance != null)
            {
                avatarInstance.transform.position = Vector3.zero;
                avatarInstance.transform.rotation = Quaternion.Euler(0, 180f, 0);
            }
        }

        #endregion

        #region Playback Transport

        private int lastTogglePlayFrame = -1;
        private float lastTogglePlayTime = -1f;

        public void TogglePlayPause()
        {
            // Debounce guard to prevent double-execution from UI submit and keyboard event in same frame
            if (Time.frameCount == lastTogglePlayFrame || (Time.unscaledTime - lastTogglePlayTime) < 0.15f)
            {
                return;
            }
            lastTogglePlayFrame = Time.frameCount;
            lastTogglePlayTime = Time.unscaledTime;

            if (IsTutorialActive)
            {
                if (isPlaying)
                {
                    PauseClip();
                }
                ShowNotification("Motion playback is disabled during the tutorial.", 2.5f);
                return;
            }

            if (!HasClipLoaded)
            {
                ShowNotification("No .lsc motion clip loaded. Open or import a clip first.", 2.5f);
                return;
            }

            if (isPlaying) PauseClip();
            else PlayClip();
        }

        public void PlayClip()
        {
            if (IsTutorialActive)
            {
                if (isPlaying)
                {
                    PauseClip();
                }
                ShowNotification("Motion playback is disabled during the tutorial.", 2.5f);
                return;
            }

            if (!HasClipLoaded) return;

            bool loopTrim = loopTrimToggle != null && loopTrimToggle.isOn;
            int stopFrame = (trimOutFrame > 0 && trimOutFrame < TotalFrames) ? trimOutFrame : Mathf.Max(0, TotalFrames - 1);
            int startFrame = Mathf.Clamp(trimInFrame, 0, stopFrame);

            if (loopTrim)
            {
                if (currentFrame < startFrame || currentFrame >= stopFrame)
                {
                    SeekToFrame(startFrame);
                }
            }
            else
            {
                if (currentFrame >= stopFrame)
                {
                    SeekToFrame(startFrame);
                }
            }

            isPlaying = true;
            UpdatePlayPauseButtonVisuals(true);
        }

        public void PauseClip()
        {
            isPlaying = false;
            UpdatePlayPauseButtonVisuals(false);
        }

        public void StepFrames(int delta)
        {
            if (!HasClipLoaded) return;
            if (isPlaying) PauseClip();

            int targetFrame = Mathf.Clamp(currentFrame + delta, 0, TotalFrames - 1);
            SeekToFrame(targetFrame);
        }

        public void SeekToFrame(int frameIndex)
        {
            if (!HasClipLoaded) return;

            currentFrame = Mathf.Clamp(frameIndex, 0, TotalFrames - 1);
            floatFrameIndex = currentFrame;

            if (timelineSlider != null && !isUserScrubbing)
            {
                timelineSlider.SetValueWithoutNotify(currentFrame);
            }

            EvaluateFrame(currentFrame);
            UpdateMetricsReadouts();
        }

        public void SetPlaybackSpeed(float speed)
        {
            playbackSpeed = Mathf.Max(0.1f, speed);

            HighlightSpeedButton(speedQuarterBtn, Mathf.Approximately(playbackSpeed, 0.25f));
            HighlightSpeedButton(speedHalfBtn, Mathf.Approximately(playbackSpeed, 0.5f));
            HighlightSpeedButton(speedNormalBtn, Mathf.Approximately(playbackSpeed, 1.0f));
            HighlightSpeedButton(speedDoubleBtn, Mathf.Approximately(playbackSpeed, 2.0f));

            ShowNotification($"Playback Speed: {playbackSpeed}x", 1.5f);
        }

        private void HighlightSpeedButton(Button btn, bool isActive)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = isActive ? ModernUITheme.BtnPlay : ModernUITheme.BtnSlateDark;
            }
        }

        private void AdvancePlayback(float dt)
        {
            if (IsTutorialActive)
            {
                PauseClip();
                return;
            }

            float effectiveFPS = NativeFPS * playbackSpeed;
            floatFrameIndex += dt * effectiveFPS;

            bool loopTrim = loopTrimToggle != null && loopTrimToggle.isOn;
            int stopFrame = (trimOutFrame > 0 && trimOutFrame < TotalFrames) ? trimOutFrame : Mathf.Max(0, TotalFrames - 1);
            int startFrame = Mathf.Clamp(trimInFrame, 0, stopFrame);

            if (loopTrim)
            {
                if (floatFrameIndex >= stopFrame)
                {
                    floatFrameIndex = startFrame;
                }
            }
            else
            {
                if (floatFrameIndex >= stopFrame)
                {
                    floatFrameIndex = stopFrame;
                    PauseClip();
                }
            }

            int newIntFrame = Mathf.Clamp(Mathf.RoundToInt(floatFrameIndex), 0, TotalFrames - 1);
            if (newIntFrame != currentFrame)
            {
                currentFrame = newIntFrame;
                if (timelineSlider != null)
                {
                    timelineSlider.SetValueWithoutNotify(currentFrame);
                }
                EvaluateFrame(currentFrame);
                UpdateMetricsReadouts();
            }
        }

        private void OnTimelineSliderChanged(float value)
        {
            if (!HasClipLoaded) return;
            SeekToFrame(Mathf.RoundToInt(value));
            if (isUserScrubbing)
            {
                UpdateHoverPreviewFromCurrentFrame();
            }
        }

        private bool IsSpaceBarDown()
        {
            if (Input.GetKeyDown(KeyCode.Space)) return true;
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                return true;
            }
#endif
            return false;
        }

        private bool IsAnyInputFieldActivelyFocused()
        {
            if (clipTitleInput != null && clipTitleInput.isFocused) return true;
            if (athleteNameInput != null && athleteNameInput.isFocused) return true;
            if (coachNotesInput != null && coachNotesInput.isFocused) return true;
            return ModernUITheme.IsAnyInputFieldFocused();
        }

        private void HandleKeyboardShortcuts()
        {
            if (IsTutorialActive)
            {
                if (IsSpaceBarDown())
                {
                    ShowNotification("Motion playback is disabled during the tutorial.", 2.5f);
                }
                return;
            }

            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.Q))
            {
                QuitConfirmationPrompt.Show();
                return;
            }

            if (IsSpaceBarDown())
            {
                TogglePlayPause();
            }
            else if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.N))
            {
                StartNewSession();
            }
            else if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.LeftBracket))
            {
                SetTrimInToCurrent();
            }
            else if (Input.GetKeyDown(KeyCode.O) || Input.GetKeyDown(KeyCode.RightBracket))
            {
                SetTrimOutToCurrent();
            }
            else if (Input.GetKeyDown(KeyCode.LeftArrow))
            {
                StepFrames(-1);
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow))
            {
                StepFrames(1);
            }
            else if (Input.GetKeyDown(KeyCode.Home))
            {
                JumpToTrimIn();
            }
            else if (Input.GetKeyDown(KeyCode.End))
            {
                JumpToTrimOut();
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                ResetTrim();
            }
            else if (Input.GetKeyDown(KeyCode.B))
            {
                CutAtCurrentFrame();
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                ReturnToMainScene();
            }
        }

        public void CutAtCurrentFrame()
        {
            if (!HasClipLoaded)
            {
                ShowNotification("No motion clip loaded to cut.", 2.5f);
                return;
            }

            int maxFrame = Mathf.Max(0, TotalFrames - 1);

            // 1. Initial cut on a fresh clip (or after Reset Trim):
            // The first cut sets Start at the current playhead position.
            if (!hasCutStart && trimInFrame == 0 && trimOutFrame >= maxFrame)
            {
                SetTrimInToCurrent();
                hasCutStart = true;
                ShowNotification($"✂ Cut Start: Frame {trimInFrame} ({FormatTime(trimInFrame)}). Scrub forward and click Cut to set End.", 3f);
                return;
            }

            // 2. Second cut in sequence:
            // If Start was cut and user scrubs forward, this sets the End boundary!
            if (hasCutStart)
            {
                if (currentFrame > trimInFrame)
                {
                    SetTrimOutToCurrent();
                    hasCutStart = false;
                    int trimmedCount = Mathf.Max(1, trimOutFrame - trimInFrame + 1);
                    ShowNotification($"✂ Cut End: Frame {trimOutFrame} ({FormatTime(trimOutFrame)}). Range: [{trimInFrame}f - {trimOutFrame}f] ({trimmedCount}f)", 3f);
                }
                else
                {
                    SetTrimInToCurrent();
                    hasCutStart = true;
                    ShowNotification($"✂ Updated Cut Start: Frame {trimInFrame} ({FormatTime(trimInFrame)}). Scrub forward and click Cut to set End.", 3f);
                }
                return;
            }

            // 3. Subsequent cuts (both boundaries already established):
            // Fine-tune whichever boundary the playhead is at or closest to.
            if (currentFrame <= trimInFrame)
            {
                SetTrimInToCurrent();
                ShowNotification($"✂ Cut Start: Frame {trimInFrame} ({FormatTime(trimInFrame)})", 2f);
            }
            else if (currentFrame >= trimOutFrame)
            {
                SetTrimOutToCurrent();
                ShowNotification($"✂ Cut End: Frame {trimOutFrame} ({FormatTime(trimOutFrame)})", 2f);
            }
            else
            {
                int distToIn = Mathf.Abs(currentFrame - trimInFrame);
                int distToOut = Mathf.Abs(currentFrame - trimOutFrame);
                if (distToOut < distToIn)
                {
                    SetTrimOutToCurrent();
                    ShowNotification($"✂ Cut End: Frame {trimOutFrame} ({FormatTime(trimOutFrame)})", 2f);
                }
                else
                {
                    SetTrimInToCurrent();
                    ShowNotification($"✂ Cut Start: Frame {trimInFrame} ({FormatTime(trimInFrame)})", 2f);
                }
            }
        }

        #endregion

        #region Trimming Operations (.LSC)

        public void SetTrimInToCurrent()
        {
            if (!HasClipLoaded) return;

            int newIn = Mathf.Clamp(currentFrame, 0, Mathf.Max(0, TotalFrames - 1));
            // Ensure cut succeeds at whatever position it is at:
            if (newIn >= trimOutFrame)
            {
                trimOutFrame = Mathf.Max(0, TotalFrames - 1);
                if (newIn >= trimOutFrame)
                {
                    newIn = Mathf.Max(0, trimOutFrame - 1);
                }
            }

            trimInFrame = newIn;
            hasCutStart = true;
            hasUserSavedTrimmedClip = false;
            savedTrimmedClip = null;
            InvalidateAutoDetectedStagesOnTrimChange();
            UpdateTrimVisuals();
            UpdateMetricsReadouts();
            ShowNotification($"✂ Cut Start: Frame {trimInFrame} ({FormatTime(trimInFrame)})", 2f);
        }

        public void SetTrimOutToCurrent()
        {
            if (!HasClipLoaded) return;

            int newOut = Mathf.Clamp(currentFrame, 0, Mathf.Max(0, TotalFrames - 1));
            // Ensure cut succeeds at whatever position it is at:
            if (newOut <= trimInFrame)
            {
                trimInFrame = 0;
                if (newOut <= trimInFrame)
                {
                    trimOutFrame = Mathf.Min(TotalFrames - 1, trimInFrame + 1);
                }
            }

            trimOutFrame = newOut;
            hasCutStart = false;
            hasUserSavedTrimmedClip = false;
            savedTrimmedClip = null;
            InvalidateAutoDetectedStagesOnTrimChange();
            UpdateTrimVisuals();
            UpdateMetricsReadouts();
            ShowNotification($"✂ Cut End: Frame {trimOutFrame} ({FormatTime(trimOutFrame)})", 2f);
        }

        public void JumpToTrimIn()
        {
            if (!HasClipLoaded) return;
            SeekToFrame(trimInFrame);
        }

        public void JumpToTrimOut()
        {
            if (!HasClipLoaded) return;
            SeekToFrame(trimOutFrame);
        }

        public struct StageBoundaryInfo
        {
            public string stageName;
            public int startFrame;
            public int endFrame;
        }

        /// <summary>
        /// Retrieves the list of detected motion stage boundaries (Run-Up, Preparation, Kick, Follow-Through)
        /// in chronological order of their start frames.
        /// </summary>
        public List<StageBoundaryInfo> GetDetectedStageBoundaries()
        {
            EnsureStagesDetected();

            var list = new List<StageBoundaryInfo>();
            int maxF = Mathf.Max(0, TotalFrames - 1);

            if (hasDetectedRunSegment)
            {
                list.Add(new StageBoundaryInfo
                {
                    stageName = "Run-Up",
                    startFrame = Mathf.Clamp(detectedRunStartFrame, 0, maxF),
                    endFrame = Mathf.Clamp(detectedRunEndFrame, 0, maxF)
                });
            }

            if (hasDetectedPrepSegment)
            {
                list.Add(new StageBoundaryInfo
                {
                    stageName = "Preparation",
                    startFrame = Mathf.Clamp(detectedPrepStartFrame, 0, maxF),
                    endFrame = Mathf.Clamp(detectedPrepEndFrame, 0, maxF)
                });
            }

            if (hasDetectedKickSegment)
            {
                list.Add(new StageBoundaryInfo
                {
                    stageName = "Kick",
                    startFrame = Mathf.Clamp(detectedKickStartFrame, 0, maxF),
                    endFrame = Mathf.Clamp(detectedKickEndFrame, 0, maxF)
                });
            }

            if (hasDetectedFollowSegment)
            {
                list.Add(new StageBoundaryInfo
                {
                    stageName = "Follow-Through",
                    startFrame = Mathf.Clamp(detectedFollowStartFrame, 0, maxF),
                    endFrame = Mathf.Clamp(detectedFollowEndFrame, 0, maxF)
                });
            }

            // Fallback: If no segments were detected but clip has keyPoses, incorporate keyPoses
            if (list.Count == 0 && currentClip != null && currentClip.keyPoses != null)
            {
                foreach (var kp in currentClip.keyPoses)
                {
                    if (kp == null) continue;
                    string sName = !string.IsNullOrEmpty(kp.name) ? kp.name : kp.stageType;
                    list.Add(new StageBoundaryInfo
                    {
                        stageName = sName,
                        startFrame = Mathf.Clamp(kp.frameIndex, 0, maxF),
                        endFrame = Mathf.Clamp(kp.frameIndex, 0, maxF)
                    });
                }
            }

            // Sort ascending by startFrame
            list.Sort((a, b) => a.startFrame.CompareTo(b.startFrame));

            // Deduplicate stages with identical startFrame
            var unique = new List<StageBoundaryInfo>();
            for (int i = 0; i < list.Count; i++)
            {
                if (i == 0 || list[i].startFrame != list[i - 1].startFrame)
                {
                    unique.Add(list[i]);
                }
            }

            return unique;
        }

        private void GetActiveTrimRange(out int startFrame, out int stopFrame)
        {
            int maxIdx = Mathf.Max(0, TotalFrames - 1);
            stopFrame = (trimOutFrame > 0 && trimOutFrame < TotalFrames) ? trimOutFrame : maxIdx;
            startFrame = Mathf.Clamp(trimInFrame, 0, stopFrame);
        }

        private void ClearDetectedStageSegments()
        {
            hasDetectedRunSegment = false;
            detectedRunStartFrame = 0;
            detectedRunEndFrame = 0;
            hasDetectedPrepSegment = false;
            detectedPrepStartFrame = 0;
            detectedPrepEndFrame = 0;
            hasDetectedKickSegment = false;
            detectedKickStartFrame = 0;
            detectedKickEndFrame = 0;
            hasDetectedFollowSegment = false;
            detectedFollowStartFrame = 0;
            detectedFollowEndFrame = 0;
            hasUserTriggeredAutoDetect = false;
        }

        private void TryRestoreSplitScreenAutoDetectForClip(LeSoCoClip clip)
        {
            if (clip == null || runtimeFrames == null || runtimeFrames.Count <= 1) return;

            LeSoCo.PoseAssess.KickStageDetectionResult matched = null;

            if (LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachAutoDetected &&
                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachDetectionResult != null &&
                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachDetectionResult.success &&
                MatchesSplitScreenHandoffClip(
                    clip,
                    LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachClip,
                    LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachPath,
                    expectCoachSide: true))
            {
                matched = LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachDetectionResult;
            }
            else if (LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeAutoDetected &&
                     LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeDetectionResult != null &&
                     LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeDetectionResult.success &&
                     MatchesSplitScreenHandoffClip(
                         clip,
                         LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeClip,
                         LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineePath,
                         expectCoachSide: false))
            {
                matched = LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeDetectionResult;
            }

            if (matched != null)
            {
                ApplyDetectionResultToTimelineSegments(matched, 0, Mathf.Max(0, TotalFrames - 1));
                hasUserTriggeredAutoDetect = true;
            }
        }

        private bool MatchesSplitScreenHandoffClip(LeSoCoClip clip, LeSoCoClip handoffClip, string handoffPath, bool expectCoachSide)
        {
            if (clip == null) return false;
            if (handoffClip != null && ReferenceEquals(clip, handoffClip)) return true;

            if (!string.IsNullOrEmpty(loadedFilePath) && !string.IsNullOrEmpty(handoffPath) &&
                !loadedFilePath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string fullLoaded = Path.GetFullPath(loadedFilePath);
                    string fullHandoff = Path.GetFullPath(handoffPath);
                    if (string.Equals(fullLoaded, fullHandoff, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch { }
            }

            bool isSessionContext = isImportingSessionHandoff ||
                                    ReferenceEquals(clip, ActiveSessionClip) ||
                                    (expectCoachSide && ReferenceEquals(clip, SessionCoachClip)) ||
                                    (!expectCoachSide && ReferenceEquals(clip, SessionTraineeClip));

            if (!isSessionContext || handoffClip == null) return false;

            bool clipIsCoach = ActiveSessionClipSource == "Coach Standard" ||
                               (clip.metadata != null && clip.metadata.isCoachStandard) ||
                               SessionActiveMode == "Coach";
            if (clipIsCoach != expectCoachSide) return false;

            int countA = runtimeFrames != null ? runtimeFrames.Count : clip.frameCount;
            int countB = (handoffClip.metadata != null && handoffClip.metadata.frameCount > 0) ? handoffClip.metadata.frameCount : handoffClip.frameCount;
            string titleA = clip.metadata?.title ?? "";
            string titleB = handoffClip.metadata?.title ?? "";
            return countA > 0 && countA == countB && string.Equals(titleA, titleB, StringComparison.Ordinal);
        }

        private void ApplyDetectionResultToTimelineSegments(LeSoCo.PoseAssess.KickStageDetectionResult result, int startFrame, int stopFrame)
        {
            if (result == null || !result.success || currentClip == null) return;

            var detectedPoses = new List<KeyPoseData>();

            if (result.isRunDetected)
            {
                hasDetectedRunSegment = true;
                detectedRunStartFrame = Mathf.Clamp(startFrame + result.runStartFrame, startFrame, stopFrame);
                detectedRunEndFrame = Mathf.Clamp(startFrame + result.runEndFrame, detectedRunStartFrame, stopFrame);

                KeyPoseData runPose = result.runUp.ToKeyPoseData(1);
                runPose.name = "Run";
                runPose.stageType = KeyPoseStageType.RunUp.ToString();
                runPose.frameIndex = Mathf.Clamp(startFrame + result.runPeakFrame, detectedRunStartFrame, detectedRunEndFrame);
                runPose.coachReferenceFrame = runPose.frameIndex;
                runPose.timeStamp = (float)runPose.frameIndex / NativeFPS;
                detectedPoses.Add(runPose);
            }
            else
            {
                hasDetectedRunSegment = false;
                detectedRunStartFrame = 0;
                detectedRunEndFrame = 0;
            }

            if (result.isPreparationDetected)
            {
                hasDetectedPrepSegment = true;
                detectedPrepStartFrame = hasDetectedRunSegment
                    ? detectedRunEndFrame
                    : Mathf.Clamp(startFrame + result.prepStartFrame, startFrame, stopFrame);
                detectedPrepEndFrame = Mathf.Clamp(startFrame + result.prepEndFrame, detectedPrepStartFrame, stopFrame);

                KeyPoseData prepPose = result.preparation.ToKeyPoseData(detectedPoses.Count + 1);
                prepPose.name = "Preparation";
                prepPose.stageType = KeyPoseStageType.WindUp.ToString();
                prepPose.frameIndex = Mathf.Clamp(startFrame + result.prepPeakFrame, detectedPrepStartFrame, detectedPrepEndFrame);
                prepPose.coachReferenceFrame = prepPose.frameIndex;
                prepPose.timeStamp = (float)prepPose.frameIndex / NativeFPS;
                detectedPoses.Add(prepPose);
            }
            else
            {
                hasDetectedPrepSegment = false;
                detectedPrepStartFrame = 0;
                detectedPrepEndFrame = 0;
            }

            if (result.isKickDetected)
            {
                hasDetectedKickSegment = true;
                detectedKickStartFrame = hasDetectedPrepSegment
                    ? detectedPrepEndFrame
                    : (hasDetectedRunSegment ? detectedRunEndFrame : Mathf.Clamp(startFrame + result.kickStartFrame, startFrame, stopFrame));
                detectedKickEndFrame = Mathf.Clamp(startFrame + result.kickEndFrame, detectedKickStartFrame, stopFrame);

                KeyPoseData kickPose = result.ballContact.ToKeyPoseData(detectedPoses.Count + 1);
                kickPose.name = "Kick";
                kickPose.stageType = KeyPoseStageType.Impact.ToString();
                kickPose.frameIndex = Mathf.Clamp(startFrame + result.kickImpactFrame, detectedKickStartFrame, detectedKickEndFrame);
                kickPose.coachReferenceFrame = kickPose.frameIndex;
                kickPose.timeStamp = (float)kickPose.frameIndex / NativeFPS;
                detectedPoses.Add(kickPose);
            }
            else
            {
                hasDetectedKickSegment = false;
                detectedKickStartFrame = 0;
                detectedKickEndFrame = 0;
            }

            if (result.isFollowThroughDetected)
            {
                hasDetectedFollowSegment = true;
                detectedFollowStartFrame = hasDetectedKickSegment
                    ? detectedKickEndFrame
                    : (hasDetectedPrepSegment ? detectedPrepEndFrame : (hasDetectedRunSegment ? detectedRunEndFrame : Mathf.Clamp(startFrame + result.followStartFrame, startFrame, stopFrame)));
                detectedFollowEndFrame = Mathf.Clamp(startFrame + result.followEndFrame, detectedFollowStartFrame, stopFrame);

                KeyPoseData followPose = result.followThrough.ToKeyPoseData(detectedPoses.Count + 1);
                followPose.name = "Follow-Through";
                followPose.stageType = KeyPoseStageType.FollowThrough.ToString();
                followPose.frameIndex = Mathf.Clamp(startFrame + result.followApexFrame, detectedFollowStartFrame, detectedFollowEndFrame);
                followPose.coachReferenceFrame = followPose.frameIndex;
                followPose.timeStamp = (float)followPose.frameIndex / NativeFPS;
                detectedPoses.Add(followPose);
            }
            else
            {
                hasDetectedFollowSegment = false;
                detectedFollowStartFrame = 0;
                detectedFollowEndFrame = 0;
            }

            currentClip.keyPoses = detectedPoses;
            if (currentClip.metadata != null)
            {
                currentClip.metadata.hasKeyPoses = detectedPoses.Count > 0;
            }
        }

        private void InvalidateAutoDetectedStagesOnTrimChange()
        {
            bool hadDetected = hasDetectedRunSegment || hasDetectedPrepSegment || hasDetectedKickSegment || hasDetectedFollowSegment;
            ClearDetectedStageSegments();
            ShowStagesPopupOnReturn = false;
            LastAutoDetectResult = null;

            if (currentClip != null && currentClip.keyPoses != null)
            {
                currentClip.keyPoses.RemoveAll(p => p == null || p.autoDetected);
                if (currentClip.metadata != null)
                {
                    currentClip.metadata.hasKeyPoses = currentClip.keyPoses.Count > 0;
                }
            }

            if (hadDetected)
            {
                RebuildTimelinePoseMarkers();
            }
        }

        /// <summary>
        /// Ensures motion stages have been detected for the current clip.
        /// If not yet detected, automatically runs AutoDetectFourStages() or loads from keyPoses.
        /// </summary>
        public void EnsureStagesDetected()
        {
            if (hasDetectedRunSegment || hasDetectedPrepSegment || hasDetectedKickSegment || hasDetectedFollowSegment)
            {
                return;
            }

            GetActiveTrimRange(out int startFrame, out int stopFrame);

            if (currentClip != null && currentClip.keyPoses != null && currentClip.keyPoses.Count > 0)
            {
                bool foundAny = false;
                foreach (var pose in currentClip.keyPoses)
                {
                    if (pose == null) continue;
                    if (pose.frameIndex < startFrame || pose.frameIndex > stopFrame) continue;
                    bool isRun = pose.stageType == KeyPoseStageType.RunUp.ToString() ||
                                 (pose.name != null && pose.name.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0);
                    bool isPrep = !isRun && (pose.stageType == KeyPoseStageType.WindUp.ToString() ||
                                             pose.stageType == KeyPoseStageType.Preparation.ToString() ||
                                             (pose.name != null && pose.name.IndexOf("Prep", StringComparison.OrdinalIgnoreCase) >= 0));
                    bool isKick = !isRun && !isPrep && (pose.stageType == KeyPoseStageType.Impact.ToString() ||
                                                        pose.stageType == KeyPoseStageType.BallContact.ToString() ||
                                                        (pose.name != null && (pose.name.IndexOf("Kick", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                               pose.name.IndexOf("Contact", StringComparison.OrdinalIgnoreCase) >= 0)));
                    bool isFollow = !isRun && !isPrep && !isKick && (pose.stageType == KeyPoseStageType.FollowThrough.ToString() ||
                                                                     (pose.name != null && pose.name.IndexOf("Follow", StringComparison.OrdinalIgnoreCase) >= 0));

                    if (isRun) { hasDetectedRunSegment = true; detectedRunStartFrame = pose.frameIndex; foundAny = true; }
                    else if (isPrep) { hasDetectedPrepSegment = true; detectedPrepStartFrame = pose.frameIndex; foundAny = true; }
                    else if (isKick) { hasDetectedKickSegment = true; detectedKickStartFrame = pose.frameIndex; foundAny = true; }
                    else if (isFollow) { hasDetectedFollowSegment = true; detectedFollowStartFrame = pose.frameIndex; foundAny = true; }
                }

                if (foundAny) return;
            }

            int activeCount = (runtimeFrames != null && runtimeFrames.Count > 0) ? (stopFrame - startFrame + 1) : 0;
            if (currentClip != null && activeCount >= 10)
            {
                AutoDetectFourStagesInternal(triggeredByUserButton: false);
            }
        }

        /// <summary>
        /// Jumps the playhead backward to the first frame of the previous motion stage (Picture 2 button).
        /// </summary>
        public void JumpToPrevStage()
        {
            if (!HasClipLoaded)
            {
                ShowNotification("No motion clip loaded.", 2.5f);
                return;
            }

            if (isPlaying) PauseClip();

            var stages = GetDetectedStageBoundaries();
            if (stages == null || stages.Count == 0)
            {
                ShowNotification("No motion stages detected in current clip.", 2.5f);
                return;
            }

            int targetFrame = -1;
            string targetName = "";

            for (int i = stages.Count - 1; i >= 0; i--)
            {
                if (stages[i].startFrame < currentFrame)
                {
                    targetFrame = stages[i].startFrame;
                    targetName = stages[i].stageName;
                    break;
                }
            }

            if (targetFrame >= 0)
            {
                SeekToFrame(targetFrame);
                ShowNotification($"⏮ Jumped to {targetName}: Frame {targetFrame}", 2f);
            }
            else
            {
                if (currentFrame != stages[0].startFrame)
                {
                    SeekToFrame(stages[0].startFrame);
                    ShowNotification($"⏮ Jumped to {stages[0].stageName}: Frame {stages[0].startFrame}", 2f);
                }
                else
                {
                    ShowNotification($"Already at first stage: {stages[0].stageName} (Frame {stages[0].startFrame})", 2f);
                }
            }
        }

        /// <summary>
        /// Jumps the playhead forward to the first frame of the next motion stage (Forward stage button).
        /// </summary>
        public void JumpToNextStage()
        {
            if (!HasClipLoaded)
            {
                ShowNotification("No motion clip loaded.", 2.5f);
                return;
            }

            if (isPlaying) PauseClip();

            var stages = GetDetectedStageBoundaries();
            if (stages == null || stages.Count == 0)
            {
                ShowNotification("No motion stages detected in current clip.", 2.5f);
                return;
            }

            int targetFrame = -1;
            string targetName = "";

            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].startFrame > currentFrame)
                {
                    targetFrame = stages[i].startFrame;
                    targetName = stages[i].stageName;
                    break;
                }
            }

            if (targetFrame >= 0)
            {
                SeekToFrame(targetFrame);
                ShowNotification($"⏭ Jumped to {targetName}: Frame {targetFrame}", 2f);
            }
            else
            {
                var last = stages[stages.Count - 1];
                ShowNotification($"Already at final stage: {last.stageName} (Frame {last.startFrame})", 2f);
            }
        }

        public void ResetTrim()
        {
            if (!HasClipLoaded) return;

            trimInFrame = 0;
            trimOutFrame = TotalFrames - 1;
            hasCutStart = false;
            hasUserSavedTrimmedClip = false;
            savedTrimmedClip = null;
            savedTrimmedClipPath = "";
            InvalidateAutoDetectedStagesOnTrimChange();
            UpdateTrimVisuals();
            UpdateMetricsReadouts();
            ShowNotification("Trim boundaries reset to full .lsc clip duration.", 2f);
        }

        /// <summary>
        /// Automatically detects the Run segment (3-criteria Run model), Preparation segment (3-criteria Wind-Up model),
        /// and Kick segment (3-criteria Strike/Impact model) on the loaded motion clip's active non-trimmed section,
        /// highlighting Run in RED, Preparation in YELLOW/GOLD, Kick in GREEN, and Follow-Through in BLUE on the timeline.
        /// </summary>
        public LeSoCo.PoseAssess.KickStageDetectionResult AutoDetectFourStages()
        {
            return AutoDetectFourStagesInternal(triggeredByUserButton: true);
        }

        private LeSoCo.PoseAssess.KickStageDetectionResult AutoDetectFourStagesInternal(bool triggeredByUserButton)
        {
            if (currentClip == null || runtimeFrames == null || runtimeFrames.Count < 10)
            {
                if (triggeredByUserButton)
                {
                    ShowNotification("Cannot auto-detect stages: clip too short or not loaded.", 3f);
                }
                return null;
            }

            GetActiveTrimRange(out int startFrame, out int stopFrame);
            int maxIdx = Mathf.Max(0, TotalFrames - 1);
            int activeCount = stopFrame - startFrame + 1;
            if (activeCount < 10)
            {
                ClearDetectedStageSegments();
                RebuildTimelinePoseMarkers();
                if (triggeredByUserButton)
                {
                    ShowNotification("Cannot auto-detect stages: trimmed selection too short (need at least 10 frames).", 3f);
                }
                return null;
            }

            bool isTrimmedRange = (startFrame > 0 || stopFrame < maxIdx);
            List<KinematicRingBuffer.FrameData> detectionFrames = isTrimmedRange
                ? runtimeFrames.GetRange(startFrame, activeCount)
                : runtimeFrames;

            var result = LeSoCo.PoseAssess.KickStageDetector.DetectStages(detectionFrames, NativeFPS, LeSoCo.PoseAssess.KickLegPreference.AutoDetect);
            if (result != null && result.success)
            {
                ApplyDetectionResultToTimelineSegments(result, startFrame, stopFrame);

                // Sync with MotionFileManager session attempt
                var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
                if (fileMgr != null && fileMgr.CurrentTraineeAttempt != null)
                {
                    fileMgr.CurrentTraineeAttempt.keyPoses = new List<KeyPoseData>(currentClip.keyPoses);
                    fileMgr.CurrentTraineeAttempt.metadata.hasKeyPoses = currentClip.metadata.hasKeyPoses;
                }

                // If RingBuffer is in scene, also update autoKeyPoses
                var ringBuffer = fileMgr != null ? fileMgr.ringBuffer : FindFirstObjectByType<KinematicRingBuffer>();
                if (ringBuffer != null)
                {
                    ringBuffer.autoKeyPoses.Clear();
                    ringBuffer.autoKeyPoses.AddRange(currentClip.keyPoses);
                }

                hasUserTriggeredAutoDetect = triggeredByUserButton;

                // Rebuild timeline keypose markers, RED run, YELLOW preparation, GREEN kick & BLUE follow-through highlights in the Motion Editor
                RebuildTimelinePoseMarkers();

                if (triggeredByUserButton)
                {
                    // Record detection handoff so returning to Coach UI displays the Auto-Detected Stages pop-up
                    ShowStagesPopupOnReturn = true;
                    LastAutoDetectResult = result;
                    LastAutoDetectClipTitle = currentClip?.metadata?.title ?? "Motion Clip";
                    Debug.Log($"[VideoEditorController] Auto-detected motion stages recorded for Coach UI pop-up (Total: {result.totalFrameCount} frames, Run={result.isRunDetected}, Prep={result.isPreparationDetected}, Kick={result.isKickDetected}, Follow={result.isFollowThroughDetected}).");
                }

                var detectedStageSummaries = new List<string>();
                if (hasDetectedRunSegment)
                {
                    float runDur = (float)Mathf.Max(1, detectedRunEndFrame - detectedRunStartFrame) / NativeFPS;
                    detectedStageSummaries.Add($"RUN (RED) F{detectedRunStartFrame}–{detectedRunEndFrame} ({runDur:F2}s, {result.runPeakSpeedMs:F1} m/s)");
                }
                if (hasDetectedPrepSegment)
                {
                    float prepDur = (float)Mathf.Max(1, detectedPrepEndFrame - detectedPrepStartFrame) / NativeFPS;
                    detectedStageSummaries.Add($"PREP (GOLD) F{detectedPrepStartFrame}–{detectedPrepEndFrame} ({prepDur:F2}s, {result.prepMaxKneeFlexionBendDeg:F0}° flex)");
                }
                if (hasDetectedKickSegment)
                {
                    float kickDur = (float)Mathf.Max(1, detectedKickEndFrame - detectedKickStartFrame) / NativeFPS;
                    detectedStageSummaries.Add($"KICK (GREEN) F{detectedKickStartFrame}–{detectedKickEndFrame} ({kickDur:F2}s, {result.kickContactSpeedMs:F1} m/s, {result.kickKneeSnapAngVelDegPerSec:F0}°/s snap)");
                }
                if (hasDetectedFollowSegment)
                {
                    float followDur = (float)Mathf.Max(1, detectedFollowEndFrame - detectedFollowStartFrame) / NativeFPS;
                    detectedStageSummaries.Add($"FOLLOW (BLUE) F{detectedFollowStartFrame}–{detectedFollowEndFrame} ({followDur:F2}s, {result.followApexHeightMeters:F2}m apex)");
                }

                if (detectedStageSummaries.Count > 0)
                {
                    ShowNotification($"🎯 Auto-Detected: {string.Join(" | ", detectedStageSummaries)}", 5.0f);
                }
                else
                {
                    ShowNotification("No Run, Preparation, Kick, or Follow-Through phase detected in this motion clip.", 3.8f);
                }
            }
            else
            {
                ClearDetectedStageSegments();
                ShowStagesPopupOnReturn = false;
                LastAutoDetectResult = null;
                RebuildTimelinePoseMarkers();
                if (triggeredByUserButton)
                {
                    ShowNotification($"Stage detection warning: {result?.statusMessage ?? "Inconclusive kinematics"}", 3.5f);
                }
            }

            return result;
        }

        #region Timeline Key Pose Markers

        /// <summary>
        /// Updates the RED Run segment highlight overlay on the timeline track (`Block_Track_V1`)
        /// spanning from `detectedRunStartFrame` to `detectedRunEndFrame`.
        /// </summary>
        private void UpdateRunSegmentHighlight()
        {
            Transform blockV1T = null;
            if (trimDimLeft != null) blockV1T = trimDimLeft.parent;
            if (blockV1T == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
                if (canvas != null) blockV1T = FindDeepChild(canvas.transform, "Block_Track_V1");
            }
            if (blockV1T == null && timelineSlider != null)
            {
                blockV1T = timelineSlider.transform;
            }
            if (blockV1T == null) return;

            if (runSegmentHighlight == null)
            {
                Transform existing = blockV1T.Find("Run_Highlight_Red");
                if (existing != null)
                {
                    runSegmentHighlight = existing.GetComponent<RectTransform>();
                }
                else
                {
                    GameObject hlGO = new GameObject("Run_Highlight_Red", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    hlGO.transform.SetParent(blockV1T, false);
                    runSegmentHighlight = hlGO.GetComponent<RectTransform>();
                    runSegmentHighlight.anchorMin = new Vector2(0f, 0f);
                    runSegmentHighlight.anchorMax = new Vector2(0f, 1f);
                    runSegmentHighlight.pivot = new Vector2(0.5f, 0.5f);
                    runSegmentHighlight.offsetMin = Vector2.zero;
                    runSegmentHighlight.offsetMax = Vector2.zero;

                    Image hlImg = hlGO.GetComponent<Image>();
                    hlImg.color = new Color(0.92f, 0.16f, 0.16f, 0.52f); // Prominent translucent RED
                    hlImg.raycastTarget = false;

                    // Bright RED top accent bar
                    GameObject topBarGO = new GameObject("TopAccentBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    topBarGO.transform.SetParent(hlGO.transform, false);
                    RectTransform topRect = topBarGO.GetComponent<RectTransform>();
                    topRect.anchorMin = new Vector2(0f, 1f);
                    topRect.anchorMax = new Vector2(1f, 1f);
                    topRect.pivot = new Vector2(0.5f, 1f);
                    topRect.anchoredPosition = Vector2.zero;
                    topRect.sizeDelta = new Vector2(0f, 4f);
                    Image topImg = topBarGO.GetComponent<Image>();
                    topImg.color = new Color(0.98f, 0.24f, 0.24f, 0.96f);
                    topImg.raycastTarget = false;

                    // "🏃 RUN" label inside the red highlight segment
                    GameObject lblGO = new GameObject("RunLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    lblGO.transform.SetParent(hlGO.transform, false);
                    RectTransform lblRect = lblGO.GetComponent<RectTransform>();
                    lblRect.anchorMin = new Vector2(0f, 0f);
                    lblRect.anchorMax = new Vector2(1f, 1f);
                    lblRect.offsetMin = new Vector2(6f, 2f);
                    lblRect.offsetMax = new Vector2(-6f, -4f);
                    TextMeshProUGUI lblTmp = lblGO.GetComponent<TextMeshProUGUI>();
                    lblTmp.text = "🏃 RUN";
                    lblTmp.fontSize = 11f;
                    lblTmp.fontStyle = FontStyles.Bold;
                    lblTmp.color = Color.white;
                    lblTmp.alignment = TextAlignmentOptions.TopRight;
                    lblTmp.raycastTarget = false;
                }
            }

            if (!hasUserTriggeredAutoDetect || !hasDetectedRunSegment || currentClip == null || TotalFrames <= 1)
            {
                runSegmentHighlight.gameObject.SetActive(false);
                return;
            }

            int maxF = Mathf.Max(1, TotalFrames - 1);
            float startNorm = Mathf.Clamp01((float)detectedRunStartFrame / maxF);
            float endNorm = Mathf.Clamp01((float)Mathf.Max(detectedRunStartFrame + 1, detectedRunEndFrame) / maxF);

            runSegmentHighlight.anchorMin = new Vector2(startNorm, 0f);
            runSegmentHighlight.anchorMax = new Vector2(endNorm, 1f);
            runSegmentHighlight.offsetMin = Vector2.zero;
            runSegmentHighlight.offsetMax = Vector2.zero;
            runSegmentHighlight.gameObject.SetActive(true);
            runSegmentHighlight.SetAsLastSibling();
        }

        /// <summary>
        /// Updates the YELLOW / GOLD Preparation segment highlight overlay on the timeline track (`Block_Track_V1`)
        /// spanning contiguously from `detectedPrepStartFrame` to `detectedPrepEndFrame`.
        /// </summary>
        private void UpdatePrepSegmentHighlight()
        {
            Transform blockV1T = null;
            if (trimDimLeft != null) blockV1T = trimDimLeft.parent;
            if (blockV1T == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
                if (canvas != null) blockV1T = FindDeepChild(canvas.transform, "Block_Track_V1");
            }
            if (blockV1T == null && timelineSlider != null)
            {
                blockV1T = timelineSlider.transform;
            }
            if (blockV1T == null) return;

            if (prepSegmentHighlight == null)
            {
                Transform existing = blockV1T.Find("Prep_Highlight_Yellow");
                if (existing != null)
                {
                    prepSegmentHighlight = existing.GetComponent<RectTransform>();
                }
                else
                {
                    GameObject hlGO = new GameObject("Prep_Highlight_Yellow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    hlGO.transform.SetParent(blockV1T, false);
                    prepSegmentHighlight = hlGO.GetComponent<RectTransform>();
                    prepSegmentHighlight.anchorMin = new Vector2(0f, 0f);
                    prepSegmentHighlight.anchorMax = new Vector2(0f, 1f);
                    prepSegmentHighlight.pivot = new Vector2(0.5f, 0.5f);
                    prepSegmentHighlight.offsetMin = Vector2.zero;
                    prepSegmentHighlight.offsetMax = Vector2.zero;

                    Image hlImg = hlGO.GetComponent<Image>();
                    hlImg.color = new Color(0.95f, 0.76f, 0.12f, 0.50f); // Prominent translucent YELLOW / GOLD
                    hlImg.raycastTarget = false;

                    // Bright GOLD top accent bar
                    GameObject topBarGO = new GameObject("TopAccentBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    topBarGO.transform.SetParent(hlGO.transform, false);
                    RectTransform topRect = topBarGO.GetComponent<RectTransform>();
                    topRect.anchorMin = new Vector2(0f, 1f);
                    topRect.anchorMax = new Vector2(1f, 1f);
                    topRect.pivot = new Vector2(0.5f, 1f);
                    topRect.anchoredPosition = Vector2.zero;
                    topRect.sizeDelta = new Vector2(0f, 4f);
                    Image topImg = topBarGO.GetComponent<Image>();
                    topImg.color = new Color(1.0f, 0.86f, 0.22f, 0.96f);
                    topImg.raycastTarget = false;

                    // "⚡ PREP" label inside the yellow/gold highlight segment
                    GameObject lblGO = new GameObject("PrepLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    lblGO.transform.SetParent(hlGO.transform, false);
                    RectTransform lblRect = lblGO.GetComponent<RectTransform>();
                    lblRect.anchorMin = new Vector2(0f, 0f);
                    lblRect.anchorMax = new Vector2(1f, 1f);
                    lblRect.offsetMin = new Vector2(6f, 2f);
                    lblRect.offsetMax = new Vector2(-6f, -4f);
                    TextMeshProUGUI lblTmp = lblGO.GetComponent<TextMeshProUGUI>();
                    lblTmp.text = "⚡ PREP";
                    lblTmp.fontSize = 11f;
                    lblTmp.fontStyle = FontStyles.Bold;
                    lblTmp.color = new Color(0.14f, 0.10f, 0.02f, 1f);
                    lblTmp.alignment = TextAlignmentOptions.TopRight;
                    lblTmp.raycastTarget = false;
                }
            }

            if (!hasUserTriggeredAutoDetect || !hasDetectedPrepSegment || currentClip == null || TotalFrames <= 1)
            {
                prepSegmentHighlight.gameObject.SetActive(false);
                return;
            }

            int maxF = Mathf.Max(1, TotalFrames - 1);
            float startNorm = Mathf.Clamp01((float)detectedPrepStartFrame / maxF);
            float endNorm = Mathf.Clamp01((float)Mathf.Max(detectedPrepStartFrame + 1, detectedPrepEndFrame) / maxF);

            prepSegmentHighlight.anchorMin = new Vector2(startNorm, 0f);
            prepSegmentHighlight.anchorMax = new Vector2(endNorm, 1f);
            prepSegmentHighlight.offsetMin = Vector2.zero;
            prepSegmentHighlight.offsetMax = Vector2.zero;
            prepSegmentHighlight.gameObject.SetActive(true);
            prepSegmentHighlight.SetAsLastSibling();
        }

        /// <summary>
        /// Updates the GREEN Kick segment highlight overlay on the timeline track (`Block_Track_V1`)
        /// spanning contiguously from `detectedKickStartFrame` to `detectedKickEndFrame`.
        /// </summary>
        private void UpdateKickSegmentHighlight()
        {
            Transform blockV1T = null;
            if (trimDimLeft != null) blockV1T = trimDimLeft.parent;
            if (blockV1T == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
                if (canvas != null) blockV1T = FindDeepChild(canvas.transform, "Block_Track_V1");
            }
            if (blockV1T == null && timelineSlider != null)
            {
                blockV1T = timelineSlider.transform;
            }
            if (blockV1T == null) return;

            if (kickSegmentHighlight == null)
            {
                Transform existing = blockV1T.Find("Kick_Highlight_Green");
                if (existing != null)
                {
                    kickSegmentHighlight = existing.GetComponent<RectTransform>();
                }
                else
                {
                    GameObject hlGO = new GameObject("Kick_Highlight_Green", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    hlGO.transform.SetParent(blockV1T, false);
                    kickSegmentHighlight = hlGO.GetComponent<RectTransform>();
                    kickSegmentHighlight.anchorMin = new Vector2(0f, 0f);
                    kickSegmentHighlight.anchorMax = new Vector2(0f, 1f);
                    kickSegmentHighlight.pivot = new Vector2(0.5f, 0.5f);
                    kickSegmentHighlight.offsetMin = Vector2.zero;
                    kickSegmentHighlight.offsetMax = Vector2.zero;

                    Image hlImg = hlGO.GetComponent<Image>();
                    hlImg.color = new Color(0.16f, 0.82f, 0.32f, 0.52f); // Vibrant translucent GREEN
                    hlImg.raycastTarget = false;

                    // Bright GREEN top accent bar
                    GameObject topBarGO = new GameObject("TopAccentBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    topBarGO.transform.SetParent(hlGO.transform, false);
                    RectTransform topRect = topBarGO.GetComponent<RectTransform>();
                    topRect.anchorMin = new Vector2(0f, 1f);
                    topRect.anchorMax = new Vector2(1f, 1f);
                    topRect.pivot = new Vector2(0.5f, 1f);
                    topRect.anchoredPosition = Vector2.zero;
                    topRect.sizeDelta = new Vector2(0f, 4f);
                    Image topImg = topBarGO.GetComponent<Image>();
                    topImg.color = new Color(0.24f, 0.96f, 0.42f, 0.96f);
                    topImg.raycastTarget = false;

                    // "⚽ KICK" label inside the green highlight segment
                    GameObject lblGO = new GameObject("KickLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    lblGO.transform.SetParent(hlGO.transform, false);
                    RectTransform lblRect = lblGO.GetComponent<RectTransform>();
                    lblRect.anchorMin = new Vector2(0f, 0f);
                    lblRect.anchorMax = new Vector2(1f, 1f);
                    lblRect.offsetMin = new Vector2(6f, 2f);
                    lblRect.offsetMax = new Vector2(-6f, -4f);
                    TextMeshProUGUI lblTmp = lblGO.GetComponent<TextMeshProUGUI>();
                    lblTmp.text = "⚽ KICK";
                    lblTmp.fontSize = 11f;
                    lblTmp.fontStyle = FontStyles.Bold;
                    lblTmp.color = Color.white;
                    lblTmp.alignment = TextAlignmentOptions.TopRight;
                    lblTmp.raycastTarget = false;
                }
            }

            if (!hasUserTriggeredAutoDetect || !hasDetectedKickSegment || currentClip == null || TotalFrames <= 1)
            {
                kickSegmentHighlight.gameObject.SetActive(false);
                return;
            }

            int maxF = Mathf.Max(1, TotalFrames - 1);
            float startNorm = Mathf.Clamp01((float)detectedKickStartFrame / maxF);
            float endNorm = Mathf.Clamp01((float)Mathf.Max(detectedKickStartFrame + 1, detectedKickEndFrame) / maxF);

            kickSegmentHighlight.anchorMin = new Vector2(startNorm, 0f);
            kickSegmentHighlight.anchorMax = new Vector2(endNorm, 1f);
            kickSegmentHighlight.offsetMin = Vector2.zero;
            kickSegmentHighlight.offsetMax = Vector2.zero;
            kickSegmentHighlight.gameObject.SetActive(true);
            kickSegmentHighlight.SetAsLastSibling();
        }

        /// <summary>
        /// Updates the BLUE Follow-Through segment highlight overlay on the timeline track (`Block_Track_V1`)
        /// spanning contiguously from `detectedFollowStartFrame` to `detectedFollowEndFrame`.
        /// </summary>
        private void UpdateFollowSegmentHighlight()
        {
            Transform blockV1T = null;
            if (trimDimLeft != null) blockV1T = trimDimLeft.parent;
            if (blockV1T == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
                if (canvas != null) blockV1T = FindDeepChild(canvas.transform, "Block_Track_V1");
            }
            if (blockV1T == null && timelineSlider != null)
            {
                blockV1T = timelineSlider.transform;
            }
            if (blockV1T == null) return;

            if (followSegmentHighlight == null)
            {
                Transform existing = blockV1T.Find("Follow_Highlight_Blue");
                if (existing != null)
                {
                    followSegmentHighlight = existing.GetComponent<RectTransform>();
                }
                else
                {
                    GameObject hlGO = new GameObject("Follow_Highlight_Blue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    hlGO.transform.SetParent(blockV1T, false);
                    followSegmentHighlight = hlGO.GetComponent<RectTransform>();
                    followSegmentHighlight.anchorMin = new Vector2(0f, 0f);
                    followSegmentHighlight.anchorMax = new Vector2(0f, 1f);
                    followSegmentHighlight.pivot = new Vector2(0.5f, 0.5f);
                    followSegmentHighlight.offsetMin = Vector2.zero;
                    followSegmentHighlight.offsetMax = Vector2.zero;

                    Image hlImg = hlGO.GetComponent<Image>();
                    hlImg.color = new Color(0.23f, 0.51f, 0.96f, 0.52f); // Vibrant translucent Royal BLUE
                    hlImg.raycastTarget = false;

                    // Bright BLUE top accent bar
                    GameObject topBarGO = new GameObject("TopAccentBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    topBarGO.transform.SetParent(hlGO.transform, false);
                    RectTransform topRect = topBarGO.GetComponent<RectTransform>();
                    topRect.anchorMin = new Vector2(0f, 1f);
                    topRect.anchorMax = new Vector2(1f, 1f);
                    topRect.pivot = new Vector2(0.5f, 1f);
                    topRect.anchoredPosition = Vector2.zero;
                    topRect.sizeDelta = new Vector2(0f, 4f);
                    Image topImg = topBarGO.GetComponent<Image>();
                    topImg.color = new Color(0.38f, 0.65f, 0.98f, 0.96f);
                    topImg.raycastTarget = false;

                    // "🔵 FOLLOW" label inside the blue highlight segment
                    GameObject lblGO = new GameObject("FollowLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    lblGO.transform.SetParent(hlGO.transform, false);
                    RectTransform lblRect = lblGO.GetComponent<RectTransform>();
                    lblRect.anchorMin = new Vector2(0f, 0f);
                    lblRect.anchorMax = new Vector2(1f, 1f);
                    lblRect.offsetMin = new Vector2(6f, 2f);
                    lblRect.offsetMax = new Vector2(-6f, -4f);
                    TextMeshProUGUI lblTmp = lblGO.GetComponent<TextMeshProUGUI>();
                    lblTmp.text = "🔵 FOLLOW";
                    lblTmp.fontSize = 11f;
                    lblTmp.fontStyle = FontStyles.Bold;
                    lblTmp.color = Color.white;
                    lblTmp.alignment = TextAlignmentOptions.TopRight;
                    lblTmp.raycastTarget = false;
                }
            }

            if (!hasUserTriggeredAutoDetect || !hasDetectedFollowSegment || currentClip == null || TotalFrames <= 1)
            {
                followSegmentHighlight.gameObject.SetActive(false);
                return;
            }

            int maxF = Mathf.Max(1, TotalFrames - 1);
            float startNorm = Mathf.Clamp01((float)detectedFollowStartFrame / maxF);
            float endNorm = Mathf.Clamp01((float)Mathf.Max(detectedFollowStartFrame + 1, detectedFollowEndFrame) / maxF);

            followSegmentHighlight.anchorMin = new Vector2(startNorm, 0f);
            followSegmentHighlight.anchorMax = new Vector2(endNorm, 1f);
            followSegmentHighlight.offsetMin = Vector2.zero;
            followSegmentHighlight.offsetMax = Vector2.zero;
            followSegmentHighlight.gameObject.SetActive(true);
            followSegmentHighlight.SetAsLastSibling();
        }

        /// <summary>
        /// Clears and reconstructs visual Run (RED), Preparation (YELLOW/GOLD), Kick (GREEN), and Follow-Through (BLUE) markers and segment highlights
        /// directly on the Motion Editor's timeline.
        /// </summary>
        public void RebuildTimelinePoseMarkers()
        {
            UpdateRunSegmentHighlight();
            UpdatePrepSegmentHighlight();
            UpdateKickSegmentHighlight();
            UpdateFollowSegmentHighlight();

            if (timelineSlider == null) return;

            // Ensure container exists under the timeline slider
            if (poseMarkersContainer == null)
            {
                Transform existing = timelineSlider.transform.Find("KeyPoses_Markers");
                if (existing != null)
                {
                    poseMarkersContainer = existing.gameObject;
                }
                else
                {
                    poseMarkersContainer = new GameObject("KeyPoses_Markers", typeof(RectTransform));
                    poseMarkersContainer.transform.SetParent(timelineSlider.transform, false);
                }

                RectTransform pmRect = poseMarkersContainer.GetComponent<RectTransform>();
                pmRect.anchorMin = Vector2.zero;
                pmRect.anchorMax = Vector2.one;
                pmRect.offsetMin = Vector2.zero;
                pmRect.offsetMax = Vector2.zero;
                pmRect.SetAsLastSibling();
            }

            // Clear previous active markers
            foreach (var m in activePoseMarkers)
            {
                if (m != null)
                {
                    m.SetActive(false);
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            }
            activePoseMarkers.Clear();

            if (currentClip == null || currentClip.keyPoses == null || TotalFrames <= 1) return;

            // Color-code Run (RED), Preparation (YELLOW/GOLD), Kick (GREEN), and Follow-Through (BLUE) markers
            Color runRedColor = new Color(0.92f, 0.18f, 0.18f, 1f);
            Color runRedBorder = new Color(1f, 0.45f, 0.45f, 0.85f);
            Color prepGoldColor = new Color(0.95f, 0.76f, 0.12f, 1f);
            Color prepGoldBorder = new Color(1f, 0.90f, 0.42f, 0.90f);
            Color kickGreenColor = new Color(0.16f, 0.82f, 0.32f, 1f);
            Color kickGreenBorder = new Color(0.45f, 1f, 0.55f, 0.90f);
            Color followBlueColor = new Color(0.23f, 0.51f, 0.96f, 1f);
            Color followBlueBorder = new Color(0.58f, 0.77f, 1f, 0.90f);

            int maxF = TotalFrames - 1;
            for (int k = 0; k < currentClip.keyPoses.Count; k++)
            {
                var pose = currentClip.keyPoses[k];
                if (pose == null) continue;

                bool isRunPose = pose.stageType == KeyPoseStageType.RunUp.ToString() ||
                                 (pose.name != null && pose.name.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0);
                bool isPrepPose = !isRunPose && (pose.stageType == KeyPoseStageType.WindUp.ToString() ||
                                  pose.stageType == KeyPoseStageType.Preparation.ToString() ||
                                  (pose.name != null && pose.name.IndexOf("Prep", StringComparison.OrdinalIgnoreCase) >= 0));
                bool isKickPose = !isRunPose && !isPrepPose && (pose.stageType == KeyPoseStageType.Impact.ToString() ||
                                  pose.stageType == KeyPoseStageType.BallContact.ToString() ||
                                  (pose.name != null && (pose.name.IndexOf("Kick", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                         pose.name.IndexOf("Contact", StringComparison.OrdinalIgnoreCase) >= 0)));
                bool isFollowPose = !isRunPose && !isPrepPose && !isKickPose && (pose.stageType == KeyPoseStageType.FollowThrough.ToString() ||
                                    (pose.name != null && pose.name.IndexOf("Follow", StringComparison.OrdinalIgnoreCase) >= 0));

                bool isAutoStagePose = pose.autoDetected || isRunPose || isPrepPose || isKickPose || isFollowPose;
                if (isAutoStagePose && !hasUserTriggeredAutoDetect) continue;

                float percent = Mathf.Clamp01((float)pose.frameIndex / maxF);

                GameObject poseGO = new GameObject($"Marker_Pose_{pose.poseID}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Button), typeof(TooltipTrigger));
                poseGO.transform.SetParent(poseMarkersContainer.transform, false);

                float badgeWidth = isRunPose ? 34f : (isPrepPose ? 38f : (isKickPose ? 36f : (isFollowPose ? 44f : 22f)));
                RectTransform pRect = poseGO.GetComponent<RectTransform>();
                pRect.anchorMin = new Vector2(percent, 0.5f);
                pRect.anchorMax = new Vector2(percent, 0.5f);
                pRect.pivot = new Vector2(0.5f, 1f); // Sits beneath slider track
                pRect.anchoredPosition = new Vector2(0, -6f);
                pRect.sizeDelta = new Vector2(badgeWidth, 26f);

                Color markerColor = isRunPose ? runRedColor : (isPrepPose ? prepGoldColor : (isKickPose ? kickGreenColor : (isFollowPose ? followBlueColor : ModernUITheme.MarkerPose)));
                Color borderColor = isRunPose ? runRedBorder : (isPrepPose ? prepGoldBorder : (isKickPose ? kickGreenBorder : (isFollowPose ? followBlueBorder : new Color(0.2f, 0.15f, 0.05f, 0.6f))));

                // Upward Pointer Tip
                GameObject tipGO = new GameObject("PointerTip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                tipGO.transform.SetParent(poseGO.transform, false);
                RectTransform tipRect = tipGO.GetComponent<RectTransform>();
                tipRect.anchorMin = new Vector2(0.5f, 1f);
                tipRect.anchorMax = new Vector2(0.5f, 1f);
                tipRect.pivot = new Vector2(0.5f, 0.5f);
                tipRect.anchoredPosition = new Vector2(0, -4f);
                tipRect.sizeDelta = new Vector2(8, 8);
                tipRect.localRotation = Quaternion.Euler(0, 0, 45f);
                Image tipImg = tipGO.GetComponent<Image>();
                tipImg.color = markerColor;

                // Marker Badge
                GameObject badgeGO = new GameObject("Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                badgeGO.transform.SetParent(poseGO.transform, false);
                RectTransform bRect = badgeGO.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(0.5f, 0f);
                bRect.anchorMax = new Vector2(0.5f, 0f);
                bRect.pivot = new Vector2(0.5f, 0f);
                bRect.anchoredPosition = Vector2.zero;
                bRect.sizeDelta = new Vector2(badgeWidth, 18f);
                Image bImg = badgeGO.GetComponent<Image>();
                bImg.color = markerColor;
                ModernUITheme.ApplyCardOutline(badgeGO, borderColor);

                // Label ("RUN" in white on red, "PREP" in dark gold-contrast, "KICK" in white on green, "FOLLOW" in white on blue)
                string badgeLabel = pose.name.Length > 0 ? pose.name.Substring(0, 1).ToUpper() : pose.poseID.ToString();
                if (isRunPose) badgeLabel = "RUN";
                else if (isPrepPose) badgeLabel = "PREP";
                else if (isKickPose) badgeLabel = "KICK";
                else if (isFollowPose) badgeLabel = "FOLLOW";

                GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                textGO.transform.SetParent(badgeGO.transform, false);
                RectTransform tRect = textGO.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero; tRect.anchorMax = Vector2.one;
                tRect.offsetMin = Vector2.zero; tRect.offsetMax = Vector2.zero;
                TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
                tmp.text = badgeLabel;
                tmp.fontSize = (isRunPose || isPrepPose || isKickPose || isFollowPose) ? 9.5f : 10f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = (isRunPose || isKickPose || isFollowPose) ? Color.white : new Color(0.12f, 0.08f, 0.02f, 1f);
                tmp.alignment = TextAlignmentOptions.Center;

                // Tooltip
                TooltipTrigger tooltip = poseGO.GetComponent<TooltipTrigger>();
                string desc = !string.IsNullOrEmpty(pose.description) ? pose.description : "Key motion frame";
                string rangeInfo = "";
                if (isRunPose && hasDetectedRunSegment)
                {
                    rangeInfo = $"\nRun Range: Frames {detectedRunStartFrame}–{detectedRunEndFrame}";
                }
                else if (isPrepPose && hasDetectedPrepSegment)
                {
                    rangeInfo = $"\nPrep Range: Frames {detectedPrepStartFrame}–{detectedPrepEndFrame}";
                }
                else if (isKickPose && hasDetectedKickSegment)
                {
                    rangeInfo = $"\nKick Range: Frames {detectedKickStartFrame}–{detectedKickEndFrame}";
                }
                else if (isFollowPose && hasDetectedFollowSegment)
                {
                    rangeInfo = $"\nFollow Range: Frames {detectedFollowStartFrame}–{detectedFollowEndFrame}";
                }
                string titleColorHex = isRunPose ? "#FF5555" : (isPrepPose ? "#FFD13B" : (isKickPose ? "#33E066" : (isFollowPose ? "#60A5FA" : "#E2E8F0")));
                tooltip.tooltipText = $"<b><color={titleColorHex}>{pose.name}</color></b>\nPeak Frame: {pose.frameIndex} ({FormatTime(pose.frameIndex)}){rangeInfo}\n<i>{desc}</i>";
                tooltip.tooltipText = $"<b><color={titleColorHex}>{pose.name}</color></b>\nPeak Frame: {pose.frameIndex} ({FormatTime(pose.frameIndex)}){rangeInfo}\n<i>{desc}</i>";

                // Jump playhead on click
                int targetFrame = pose.frameIndex;
                Button btn = poseGO.GetComponent<Button>();
                btn.onClick.AddListener(() => {
                    SeekToFrame(targetFrame);
                    ShowNotification($"Jumped to {pose.name} (Frame {targetFrame})", 1.8f);
                });

                activePoseMarkers.Add(poseGO);
            }
        }

        #endregion

        public void EnsureTrimDimOverlays(Transform blockV1T = null)
        {
            if (blockV1T == null)
            {
                if (trimDimLeft != null) blockV1T = trimDimLeft.parent;
                else
                {
                    Canvas canvas = GetComponentInParent<Canvas>();
                    if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
                    if (canvas != null) blockV1T = FindDeepChild(canvas.transform, "Block_Track_V1");
                }
            }
            if (blockV1T == null) return;

            // Head Dim Overlay (Trimmed off head section)
            if (trimDimLeft == null)
            {
                Transform existing = blockV1T.Find("Dim_Head");
                if (existing != null)
                {
                    trimDimLeft = existing.GetComponent<RectTransform>();
                }
                else
                {
                    GameObject dimGO = new GameObject("Dim_Head", typeof(RectTransform), typeof(Image));
                    dimGO.transform.SetParent(blockV1T, false);
                    trimDimLeft = dimGO.GetComponent<RectTransform>();
                    trimDimLeft.anchorMin = new Vector2(0f, 0f);
                    trimDimLeft.anchorMax = new Vector2(0f, 1f);
                    trimDimLeft.pivot = new Vector2(0f, 0.5f);
                    trimDimLeft.offsetMin = trimDimLeft.offsetMax = Vector2.zero;

                    Image img = dimGO.GetComponent<Image>();
                    img.color = ModernUITheme.ResolveTrimDimmed;
                    img.raycastTarget = false;
                    dimGO.SetActive(false);
                }
            }

            // Tail Dim Overlay (Trimmed off tail section)
            if (trimDimRight == null)
            {
                Transform existing = blockV1T.Find("Dim_Tail");
                if (existing != null)
                {
                    trimDimRight = existing.GetComponent<RectTransform>();
                }
                else
                {
                    GameObject dimGO = new GameObject("Dim_Tail", typeof(RectTransform), typeof(Image));
                    dimGO.transform.SetParent(blockV1T, false);
                    trimDimRight = dimGO.GetComponent<RectTransform>();
                    trimDimRight.anchorMin = new Vector2(1f, 0f);
                    trimDimRight.anchorMax = new Vector2(1f, 1f);
                    trimDimRight.pivot = new Vector2(1f, 0.5f);
                    trimDimRight.offsetMin = trimDimRight.offsetMax = Vector2.zero;

                    Image img = dimGO.GetComponent<Image>();
                    img.color = ModernUITheme.ResolveTrimDimmed;
                    img.raycastTarget = false;
                    dimGO.SetActive(false);
                }
            }

            // Keep sibling order: Dim overlays sit on top of filmstrip thumbnails, and badge on top
            if (trimDimLeft != null) trimDimLeft.SetAsLastSibling();
            if (trimDimRight != null) trimDimRight.SetAsLastSibling();
            Transform badge = blockV1T.Find("Badge_Title");
            if (badge != null) badge.SetAsLastSibling();
        }

        private void UpdateTrimVisuals()
        {
            if (timelineTrackRect == null) return;

            EnsureTrimDimOverlays();

            if (TotalFrames <= 1)
            {
                if (trimRangeHighlight != null)
                {
                    trimRangeHighlight.anchorMin = Vector2.zero;
                    trimRangeHighlight.anchorMax = Vector2.one;
                    trimRangeHighlight.offsetMin = trimRangeHighlight.offsetMax = Vector2.zero;
                }
                if (trimInMarker != null)
                {
                    trimInMarker.anchorMin = new Vector2(0, 0);
                    trimInMarker.anchorMax = new Vector2(0, 1);
                    trimInMarker.anchoredPosition = Vector2.zero;
                }
                if (trimOutMarker != null)
                {
                    trimOutMarker.anchorMin = new Vector2(1, 0);
                    trimOutMarker.anchorMax = new Vector2(1, 1);
                    trimOutMarker.anchoredPosition = Vector2.zero;
                }
                if (trimDimLeft != null) trimDimLeft.gameObject.SetActive(false);
                if (trimDimRight != null) trimDimRight.gameObject.SetActive(false);
                return;
            }

            float normIn = Mathf.Clamp01((float)trimInFrame / (TotalFrames - 1));
            float normOut = Mathf.Clamp01((float)trimOutFrame / (TotalFrames - 1));

            // Shaded range highlight (Cyan active segment)
            if (trimRangeHighlight != null)
            {
                trimRangeHighlight.anchorMin = new Vector2(normIn, 0);
                trimRangeHighlight.anchorMax = new Vector2(normOut, 1);
                trimRangeHighlight.offsetMin = Vector2.zero;
                trimRangeHighlight.offsetMax = Vector2.zero;
            }

            // In marker
            if (trimInMarker != null)
            {
                trimInMarker.anchorMin = new Vector2(normIn, 0);
                trimInMarker.anchorMax = new Vector2(normIn, 1);
                trimInMarker.anchoredPosition = Vector2.zero;
            }

            // Out marker
            if (trimOutMarker != null)
            {
                trimOutMarker.anchorMin = new Vector2(normOut, 0);
                trimOutMarker.anchorMax = new Vector2(normOut, 1);
                trimOutMarker.anchoredPosition = Vector2.zero;
            }

            // Gray out trimmed-off head (left of In marker)
            if (trimDimLeft != null)
            {
                bool isHeadTrimmed = trimInFrame > 0 && normIn > 0.0001f;
                if (trimDimLeft.gameObject.activeSelf != isHeadTrimmed)
                    trimDimLeft.gameObject.SetActive(isHeadTrimmed);

                if (isHeadTrimmed)
                {
                    trimDimLeft.anchorMin = new Vector2(0f, 0f);
                    trimDimLeft.anchorMax = new Vector2(normIn, 1f);
                    trimDimLeft.offsetMin = Vector2.zero;
                    trimDimLeft.offsetMax = Vector2.zero;
                }
            }

            // Gray out trimmed-off tail (right of Out marker)
            if (trimDimRight != null)
            {
                bool isTailTrimmed = trimOutFrame < (TotalFrames - 1) && normOut < 0.9999f;
                if (trimDimRight.gameObject.activeSelf != isTailTrimmed)
                    trimDimRight.gameObject.SetActive(isTailTrimmed);

                if (isTailTrimmed)
                {
                    trimDimRight.anchorMin = new Vector2(normOut, 0f);
                    trimDimRight.anchorMax = new Vector2(1f, 1f);
                    trimDimRight.offsetMin = Vector2.zero;
                    trimDimRight.offsetMax = Vector2.zero;
                }
            }

            // Inspector readouts
            int trimmedCount = Mathf.Max(1, trimOutFrame - trimInFrame + 1);
            float trimmedDuration = (float)trimmedCount / NativeFPS;

            if (inspectorTrimInText != null)
                inspectorTrimInText.text = $"In: {trimInFrame}f ({FormatTime(trimInFrame)})";

            if (inspectorTrimOutText != null)
                inspectorTrimOutText.text = $"Out: {trimOutFrame}f ({FormatTime(trimOutFrame)})";

            if (inspectorDurationText != null)
                inspectorDurationText.text = $"{trimmedCount}f ({trimmedDuration:F2}s)";
        }

        #region Draggable Trim Markers

        /// <summary>
        /// Configures the visual appearance, grab hit targets, and raycast properties of the DaVinci Resolve Red Playhead Cursor and Line.
        /// </summary>
        public void SetupPlayheadMarkerVisuals(RectTransform cursorRect, RectTransform lineRect)
        {
            if (cursorRect != null)
            {
                cursorRect.sizeDelta = new Vector2(16, 22);
                cursorRect.pivot = new Vector2(0.5f, 1f);
                Image cursorImg = cursorRect.GetComponent<Image>();
                if (cursorImg == null) cursorImg = cursorRect.gameObject.AddComponent<Image>();
                cursorImg.color = ModernUITheme.ResolveRedPlayhead;
                cursorImg.raycastTarget = true;

                ModernUITheme.ApplyCardOutline(cursorRect.gameObject, new Color(0, 0, 0, 0.6f));
                TooltipTrigger.SetTooltip(cursorRect, "<b>Playhead Marker</b>\nClick and drag to scrub through motion frames.");
            }

            if (lineRect != null)
            {
                lineRect.pivot = new Vector2(0.5f, 0.5f);
                lineRect.sizeDelta = new Vector2(2, 0);
                Image lineImg = lineRect.GetComponent<Image>();
                if (lineImg == null) lineImg = lineRect.gameObject.AddComponent<Image>();
                lineImg.color = ModernUITheme.ResolveRedPlayhead;
                lineImg.raycastTarget = true;

                // Expand grab hit area across the tracks so user can easily grab and drag the red line anywhere
                Transform grabT = lineRect.Find("Grab_Area");
                GameObject grabGO = grabT != null ? grabT.gameObject : new GameObject("Grab_Area", typeof(RectTransform), typeof(Image));
                if (grabT == null) grabGO.transform.SetParent(lineRect, false);

                RectTransform grabRect = grabGO.GetComponent<RectTransform>();
                grabRect.anchorMin = new Vector2(0.5f, 0);
                grabRect.anchorMax = new Vector2(0.5f, 1);
                grabRect.pivot = new Vector2(0.5f, 0.5f);
                grabRect.sizeDelta = new Vector2(16, 0);
                grabRect.offsetMin = grabRect.offsetMax = Vector2.zero;

                Image grabImg = grabGO.GetComponent<Image>();
                grabImg.color = Color.clear;
                grabImg.raycastTarget = true;
                TooltipTrigger.SetTooltip(grabGO, "<b>Playhead Marker</b>\nClick and drag to scrub through motion frames.");
            }
        }

        /// <summary>
        /// Wires up pointer drag and hover event triggers for the DaVinci Resolve Red Playhead Cursor and Line.
        /// </summary>
        public void SetupPlayheadMarkerEvents(RectTransform cursorRect, RectTransform lineRect)
        {
            if (cursorRect != null)
            {
                WirePlayheadEventsToObject(cursorRect.gameObject);
            }

            if (lineRect != null)
            {
                WirePlayheadEventsToObject(lineRect.gameObject);
                Transform grabT = lineRect.Find("Grab_Area");
                if (grabT != null)
                {
                    WirePlayheadEventsToObject(grabT.gameObject);
                }
            }
        }

        private void WirePlayheadEventsToObject(GameObject go)
        {
            if (go == null) return;

            var trigger = go.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (trigger == null) trigger = go.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            trigger.triggers.Clear();

            // PointerDown
            var entryDown = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
            entryDown.callback.AddListener((data) => {
                var ped = (UnityEngine.EventSystems.PointerEventData)data;
                isDraggingPlayhead = true;
                isUserScrubbing = true;
                wasPlayingBeforeScrub = isPlaying;
                if (isPlaying) isPlaying = false;
                SetPlayheadHighlight(true);
                OnPlayheadDrag(ped);
            });
            trigger.triggers.Add(entryDown);

            // Drag
            var entryDrag = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.Drag };
            entryDrag.callback.AddListener((data) => {
                var ped = (UnityEngine.EventSystems.PointerEventData)data;
                OnPlayheadDrag(ped);
            });
            trigger.triggers.Add(entryDrag);

            // PointerUp
            var entryUp = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
            entryUp.callback.AddListener((data) => {
                isDraggingPlayhead = false;
                isUserScrubbing = false;
                SetPlayheadHighlight(false);
                if (wasPlayingBeforeScrub && !IsTutorialActive) isPlaying = true;
                HideHoverPreview();
            });
            trigger.triggers.Add(entryUp);

            // PointerEnter
            var entryEnter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            entryEnter.callback.AddListener((data) => {
                SetPlayheadHighlight(true);
                if (!isDraggingTrimIn && !isDraggingTrimOut)
                {
                    UpdateHoverPreviewFromCurrentFrame();
                }
            });
            trigger.triggers.Add(entryEnter);

            // PointerExit
            var entryExit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            entryExit.callback.AddListener((data) => {
                if (!isDraggingPlayhead)
                {
                    SetPlayheadHighlight(false);
                    HideHoverPreview();
                }
            });
            trigger.triggers.Add(entryExit);
        }

        private void SetPlayheadHighlight(bool highlight)
        {
            Color baseColor = ModernUITheme.ResolveRedPlayhead;
            Color activeColor = new Color(1f, 0.42f, 0.42f, 1f); // Vibrant light red highlight
            Color targetColor = highlight ? activeColor : baseColor;

            if (playheadCursor != null)
            {
                Image cursorImg = playheadCursor.GetComponent<Image>();
                if (cursorImg != null) cursorImg.color = targetColor;
                playheadCursor.localScale = highlight ? new Vector3(1.12f, 1.12f, 1f) : Vector3.one;
            }

            if (playheadLine != null)
            {
                Image lineImg = playheadLine.GetComponent<Image>();
                if (lineImg != null) lineImg.color = targetColor;
            }
        }

        private void OnPlayheadDrag(UnityEngine.EventSystems.PointerEventData ped)
        {
            if (!HasClipLoaded || TotalFrames <= 0) return;

            RectTransform lanesRT = timelineTrackRect != null ? (timelineTrackRect.parent as RectTransform ?? timelineTrackRect) : null;
            if (lanesRT == null && playheadCursor != null) lanesRT = playheadCursor.parent as RectTransform;
            if (lanesRT == null && timelineSlider != null) lanesRT = timelineSlider.GetComponent<RectTransform>();
            if (lanesRT == null) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(lanesRT, ped.position, ped.pressEventCamera, out Vector2 localPoint))
                return;

            float norm = Mathf.Clamp01((localPoint.x - lanesRT.rect.xMin) / Mathf.Max(1f, lanesRT.rect.width));
            int targetFrame = Mathf.RoundToInt(norm * (TotalFrames - 1));
            targetFrame = Mathf.Clamp(targetFrame, 0, Mathf.Max(0, TotalFrames - 1));

            if (targetFrame != currentFrame)
            {
                currentFrame = targetFrame;
                floatFrameIndex = (float)currentFrame;
                if (timelineSlider != null) timelineSlider.SetValueWithoutNotify(currentFrame);
                EvaluateFrame(currentFrame);
                UpdateMetricsReadouts();
            }

            UpdateHoverPreviewFromCurrentFrame();
        }

        /// <summary>
        /// Configures the visual vertical bar and ruler grip tab of a trim marker (In or Out).
        /// </summary>
        public void SetupTrimMarkerVisuals(RectTransform markerRect, bool isTrimIn)
        {
            if (markerRect == null) return;

            markerRect.sizeDelta = new Vector2(20, 0);
            markerRect.pivot = new Vector2(0.5f, 0.5f);

            Image rootImg = markerRect.GetComponent<Image>();
            if (rootImg == null) rootImg = markerRect.gameObject.AddComponent<Image>();
            rootImg.color = Color.clear;
            rootImg.raycastTarget = true;

            Color themeColor = isTrimIn ? ModernUITheme.TextAccentCyan : ModernUITheme.TextAccentGold;

            // Visual vertical bar running through the track lanes
            Transform barT = markerRect.Find("Visual_Bar");
            GameObject barGO = barT != null ? barT.gameObject : new GameObject("Visual_Bar", typeof(RectTransform), typeof(Image));
            if (barT == null) barGO.transform.SetParent(markerRect, false);

            RectTransform barRect = barGO.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.5f, 0);
            barRect.anchorMax = new Vector2(0.5f, 1);
            barRect.pivot = new Vector2(0.5f, 0.5f);
            barRect.sizeDelta = new Vector2(4, 0);
            barRect.offsetMin = new Vector2(-2, 0);
            barRect.offsetMax = new Vector2(2, -26);
            Image barImg = barGO.GetComponent<Image>();
            barImg.color = themeColor;
            barImg.raycastTarget = false;

            // Visual bracket grip tab on the ruler
            Transform gripT = markerRect.Find("Visual_Grip");
            GameObject gripGO = gripT != null ? gripT.gameObject : new GameObject("Visual_Grip", typeof(RectTransform), typeof(Image));
            if (gripT == null) gripGO.transform.SetParent(markerRect, false);

            RectTransform gripRect = gripGO.GetComponent<RectTransform>();
            gripRect.anchorMin = new Vector2(0.5f, 1);
            gripRect.anchorMax = new Vector2(0.5f, 1);
            gripRect.pivot = new Vector2(isTrimIn ? 0f : 1f, 1f);
            gripRect.sizeDelta = new Vector2(10, 24);
            gripRect.anchoredPosition = new Vector2(0, -1);
            Image gripImg = gripGO.GetComponent<Image>();
            gripImg.color = themeColor;
            gripImg.raycastTarget = false;
            ModernUITheme.ApplyCardOutline(gripGO, new Color(0, 0, 0, 0.5f));
        }

        /// <summary>
        /// Wires up pointer drag and hover event triggers for In and Out trim markers.
        /// </summary>
        public void SetupTrimMarkerEvents(RectTransform markerRect, bool isTrimIn)
        {
            if (markerRect == null) return;

            var trigger = markerRect.gameObject.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (trigger == null) trigger = markerRect.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            trigger.triggers.Clear();

            Image rootImg = markerRect.GetComponent<Image>();
            if (rootImg != null) rootImg.raycastTarget = true;

            // PointerDown
            var entryDown = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
            entryDown.callback.AddListener((data) => {
                var ped = (UnityEngine.EventSystems.PointerEventData)data;
                if (isTrimIn)
                {
                    isDraggingTrimIn = true;
                    wasPlayingBeforeScrub = isPlaying;
                    if (isPlaying) isPlaying = false;
                    SetMarkerHighlight(markerRect, true, true);
                    OnTrimInDrag(ped);
                }
                else
                {
                    isDraggingTrimOut = true;
                    wasPlayingBeforeScrub = isPlaying;
                    if (isPlaying) isPlaying = false;
                    SetMarkerHighlight(markerRect, true, false);
                    OnTrimOutDrag(ped);
                }
            });
            trigger.triggers.Add(entryDown);

            // Drag
            var entryDrag = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.Drag };
            entryDrag.callback.AddListener((data) => {
                var ped = (UnityEngine.EventSystems.PointerEventData)data;
                if (isTrimIn)
                {
                    OnTrimInDrag(ped);
                }
                else
                {
                    OnTrimOutDrag(ped);
                }
            });
            trigger.triggers.Add(entryDrag);

            // PointerUp
            var entryUp = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
            entryUp.callback.AddListener((data) => {
                if (isTrimIn)
                {
                    isDraggingTrimIn = false;
                    SetMarkerHighlight(markerRect, false, true);
                    if (wasPlayingBeforeScrub && !IsTutorialActive) isPlaying = true;
                    HideHoverPreview();
                    ShowNotification($"✂ Cut Start: Frame {trimInFrame} ({FormatTime(trimInFrame)})", 1.8f);
                }
                else
                {
                    isDraggingTrimOut = false;
                    SetMarkerHighlight(markerRect, false, false);
                    if (wasPlayingBeforeScrub && !IsTutorialActive) isPlaying = true;
                    HideHoverPreview();
                    ShowNotification($"✂ Cut End: Frame {trimOutFrame} ({FormatTime(trimOutFrame)})", 1.8f);
                }
            });
            trigger.triggers.Add(entryUp);

            // PointerEnter
            var entryEnter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            entryEnter.callback.AddListener((data) => {
                SetMarkerHighlight(markerRect, true, isTrimIn);
                if (isTrimIn)
                {
                    UpdateHoverPreviewFromMarker(markerRect, $"Trim In: {FormatTime(trimInFrame)} <color=#888>({trimInFrame}f)</color>");
                }
                else
                {
                    UpdateHoverPreviewFromMarker(markerRect, $"Trim Out: {FormatTime(trimOutFrame)} <color=#888>({trimOutFrame}f)</color>");
                }
            });
            trigger.triggers.Add(entryEnter);

            // PointerExit
            var entryExit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            entryExit.callback.AddListener((data) => {
                if ((isTrimIn && !isDraggingTrimIn) || (!isTrimIn && !isDraggingTrimOut))
                {
                    SetMarkerHighlight(markerRect, false, isTrimIn);
                    HideHoverPreview();
                }
            });
            trigger.triggers.Add(entryExit);
        }

        private void OnTrimInDrag(UnityEngine.EventSystems.PointerEventData ped)
        {
            if (!HasClipLoaded || TotalFrames <= 0) return;

            RectTransform lanesRT = timelineTrackRect != null ? (timelineTrackRect.parent as RectTransform ?? timelineTrackRect) : null;
            if (lanesRT == null) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(lanesRT, ped.position, ped.pressEventCamera, out Vector2 localPoint))
                return;

            float norm = Mathf.Clamp01((localPoint.x - lanesRT.rect.xMin) / Mathf.Max(1f, lanesRT.rect.width));
            int targetFrame = Mathf.RoundToInt(norm * (TotalFrames - 1));

            int clampedIn = Mathf.Clamp(targetFrame, 0, Mathf.Max(0, trimOutFrame - 1));

            if (clampedIn != trimInFrame)
            {
                trimInFrame = clampedIn;
                hasCutStart = true;
                hasUserSavedTrimmedClip = false;
                savedTrimmedClip = null;
                InvalidateAutoDetectedStagesOnTrimChange();
                currentFrame = trimInFrame;
                floatFrameIndex = (float)currentFrame;
                if (timelineSlider != null) timelineSlider.SetValueWithoutNotify(currentFrame);
                EvaluateFrame(currentFrame);
                UpdateTrimVisuals();
                UpdateMetricsReadouts();
            }

            UpdateHoverPreviewFromMarker(trimInMarker, $"Trim In: {FormatTime(trimInFrame)} <color=#888>({trimInFrame}f)</color>");
        }

        private void OnTrimOutDrag(UnityEngine.EventSystems.PointerEventData ped)
        {
            if (!HasClipLoaded || TotalFrames <= 0) return;

            RectTransform lanesRT = timelineTrackRect != null ? (timelineTrackRect.parent as RectTransform ?? timelineTrackRect) : null;
            if (lanesRT == null) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(lanesRT, ped.position, ped.pressEventCamera, out Vector2 localPoint))
                return;

            float norm = Mathf.Clamp01((localPoint.x - lanesRT.rect.xMin) / Mathf.Max(1f, lanesRT.rect.width));
            int targetFrame = Mathf.RoundToInt(norm * (TotalFrames - 1));

            int clampedOut = Mathf.Clamp(targetFrame, trimInFrame + 1, TotalFrames - 1);

            if (clampedOut != trimOutFrame)
            {
                trimOutFrame = clampedOut;
                hasCutStart = false;
                hasUserSavedTrimmedClip = false;
                savedTrimmedClip = null;
                InvalidateAutoDetectedStagesOnTrimChange();
                currentFrame = trimOutFrame;
                floatFrameIndex = (float)currentFrame;
                if (timelineSlider != null) timelineSlider.SetValueWithoutNotify(currentFrame);
                EvaluateFrame(currentFrame);
                UpdateTrimVisuals();
                UpdateMetricsReadouts();
            }

            UpdateHoverPreviewFromMarker(trimOutMarker, $"Trim Out: {FormatTime(trimOutFrame)} <color=#888>({trimOutFrame}f)</color>");
        }

        private void SetMarkerHighlight(RectTransform markerRect, bool highlight, bool isTrimIn)
        {
            if (markerRect == null) return;
            Color normalColor = isTrimIn ? ModernUITheme.TextAccentCyan : ModernUITheme.TextAccentGold;
            Color activeColor = isTrimIn ? new Color(0.65f, 0.95f, 1f, 1f) : new Color(1f, 0.92f, 0.55f, 1f);
            Color targetColor = highlight ? activeColor : normalColor;

            Image[] imgs = markerRect.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < imgs.Length; i++)
            {
                if (imgs[i].gameObject == markerRect.gameObject && imgs[i].color.a == 0f) continue;
                imgs[i].color = targetColor;
            }
        }

        private void UpdateHoverPreviewFromMarker(RectTransform markerRect, string infoText)
        {
            if (markerRect == null || hoverPreviewCard == null) return;

            RectTransform lanesRT = timelineTrackRect != null ? (timelineTrackRect.parent as RectTransform ?? timelineTrackRect) : null;
            if (lanesRT == null) return;

            if (hoverPreviewCard.transform.parent != lanesRT)
            {
                hoverPreviewCard.transform.SetParent(lanesRT, false);
            }
            hoverPreviewCard.transform.SetAsLastSibling();

            RectTransform cardRT = hoverPreviewCard.GetComponent<RectTransform>();
            cardRT.anchorMin = new Vector2(0.5f, 0.5f);
            cardRT.anchorMax = new Vector2(0.5f, 0.5f);
            cardRT.pivot = new Vector2(0.5f, 0f);

            float cardW = cardRT.rect.width > 0 ? cardRT.rect.width : 160f;
            float minX = lanesRT.rect.xMin + cardW * 0.5f + 4f;
            float maxX = lanesRT.rect.xMax - cardW * 0.5f - 4f;

            float normX = markerRect.anchorMin.x;
            float posX = Mathf.Lerp(lanesRT.rect.xMin, lanesRT.rect.xMax, normX);
            float clampedX = Mathf.Clamp(posX, minX, maxX);
            float targetY = lanesRT.rect.yMax + 6f;

            cardRT.anchoredPosition = new Vector2(clampedX, targetY);

            if (hoverPreviewText != null)
            {
                hoverPreviewText.text = infoText;
            }

            if (hoverPreviewImage != null)
            {
                if (cinemaRenderTexture != null)
                {
                    hoverPreviewImage.texture = cinemaRenderTexture;
                }
                else if (generatedThumbnailTextures != null && generatedThumbnailTextures.Count > 0)
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(normX * (generatedThumbnailTextures.Count - 1)), 0, generatedThumbnailTextures.Count - 1);
                    hoverPreviewImage.texture = generatedThumbnailTextures[idx];
                }
            }

            if (!hoverPreviewCard.activeSelf) hoverPreviewCard.SetActive(true);
        }

        #endregion

        private void UpdateMetricsReadouts()
        {
            if (!HasClipLoaded)
            {
                if (timecodeText != null) timecodeText.text = "0.00s";
                if (monitorOverlayText != null) monitorOverlayText.text = "● 0.00s";
                if (davinciTimecodeText != null) davinciTimecodeText.text = "0.00s";
                if (frameText != null) frameText.text = "Frame: 0 / 0 (60 FPS)";
                if (trimInfoText != null) trimInfoText.text = "Trim Range: Not Set";
                if (inspectorTrimInText != null) inspectorTrimInText.text = "In: 0f (00:00.00)";
                if (inspectorTrimOutText != null) inspectorTrimOutText.text = "Out: 0f (00:00.00)";
                if (inspectorDurationText != null) inspectorDurationText.text = "0f (0.00s)";
                if (inspectorFpsText != null) inspectorFpsText.text = "FPS: --";
                if (inspectorSensorsText != null) inspectorSensorsText.text = "Sensors: --";
                if (playheadLine != null)
                {
                    playheadLine.anchorMin = Vector2.zero;
                    playheadLine.anchorMax = new Vector2(0, 1);
                    playheadLine.anchoredPosition = Vector2.zero;
                }
                if (playheadCursor != null)
                {
                    playheadCursor.anchorMin = new Vector2(0, 1);
                    playheadCursor.anchorMax = new Vector2(0, 1);
                    playheadCursor.anchoredPosition = Vector2.zero;
                }
                return;
            }

            float curSeconds = TotalFrames > 0 ? (float)currentFrame / NativeFPS : 0f;
            if (monitorOverlayText != null)
            {
                monitorOverlayText.text = $"● {curSeconds:F2}s";
            }

            if (timecodeText != null)
            {
                timecodeText.text = $"{curSeconds:F2}s";
            }

            if (davinciTimecodeText != null)
            {
                davinciTimecodeText.text = $"{curSeconds:F2}s";
            }

            if (frameText != null)
            {
                frameText.text = $"Frame: {currentFrame} / {TotalFrames} ({NativeFPS:F0} FPS)";
            }

            if (trimInfoText != null)
            {
                int trimmedCount = Mathf.Max(1, trimOutFrame - trimInFrame + 1);
                float trimmedDuration = (float)trimmedCount / NativeFPS;
                trimInfoText.text = $"Trim: [{FormatTime(trimInFrame)} ({trimInFrame}f) → {FormatTime(trimOutFrame)} ({trimOutFrame}f)] | Trimmed: {trimmedDuration:F2}s ({trimmedCount}f)";
            }

            // Update DaVinci Red Playhead Line and Cursor across all tracks
            float normPos = (TotalFrames > 1) ? Mathf.Clamp01((float)currentFrame / (TotalFrames - 1)) : 0f;
            if (playheadLine != null)
            {
                playheadLine.anchorMin = new Vector2(normPos, 0);
                playheadLine.anchorMax = new Vector2(normPos, 1);
                playheadLine.anchoredPosition = Vector2.zero;
            }

            if (playheadCursor != null)
            {
                playheadCursor.anchorMin = new Vector2(normPos, 1);
                playheadCursor.anchorMax = new Vector2(normPos, 1);
                playheadCursor.anchoredPosition = Vector2.zero;
            }
        }

        /// <summary>
        /// Formats frame count into standard DaVinci Resolve SMPTE broadcast timecode (HH:MM:SS:FF).
        /// Starts at 01:00:00:00 by default matching DaVinci Resolve's timeline start.
        /// </summary>
        public static string FormatSMPTETimecode(int frameIndex, float fps, bool startAtOneHour = true)
        {
            if (fps <= 0f) fps = 60f;
            int baseFrameOffset = startAtOneHour ? Mathf.RoundToInt(3600f * fps) : 0;
            int totalFrames = Mathf.Max(0, baseFrameOffset + frameIndex);
            int intFps = Mathf.Max(1, Mathf.RoundToInt(fps));

            int frames = totalFrames % intFps;
            int totalSeconds = totalFrames / intFps;
            int seconds = totalSeconds % 60;
            int totalMinutes = totalSeconds / 60;
            int minutes = totalMinutes % 60;
            int hours = totalMinutes / 60;

            return string.Format("{0:00}:{1:00}:{2:00}:{3:00}", hours, minutes, seconds, frames);
        }

        private void UpdateFairlightMixer(KinematicRingBuffer.FrameData frame)
        {
            if (vuMeterBarL == null || vuMeterBarR == null) return;

            float activity = 0.08f;
            if (isPlaying)
            {
                float speed = 0.4f;
                if (frame != null && frame.hipVelocity != Vector3.zero)
                {
                    speed = frame.hipVelocity.magnitude;
                }
                else if (runtimeFrames != null && currentFrame > 0 && currentFrame < runtimeFrames.Count)
                {
                    var prev = runtimeFrames[currentFrame - 1];
                    float dt = (frame != null && prev != null) ? Mathf.Max(0.0001f, frame.timeStamp - prev.timeStamp) : 0.016f;
                    speed = (frame != null && prev != null) ? Vector3.Distance(frame.hipPosition, prev.hipPosition) / dt : 0.4f;
                    if (speed < 0.01f)
                    {
                        speed = 0.35f + Mathf.Sin(Time.time * 8f) * 0.25f + UnityEngine.Random.Range(0f, 0.15f);
                    }
                }
                else
                {
                    speed = 0.35f + Mathf.Sin(Time.time * 8f) * 0.25f + UnityEngine.Random.Range(0f, 0.15f);
                }
                activity = Mathf.Clamp01(speed * 0.75f + 0.15f);
            }

            float currentL = vuMeterBarL.anchorMax.y;
            float currentR = vuMeterBarR.anchorMax.y;
            float targetL = Mathf.Clamp(activity, 0.05f, 1f);
            float targetR = Mathf.Clamp(activity * 0.96f + UnityEngine.Random.Range(-0.04f, 0.04f), 0.05f, 1f);

            float newL = Mathf.Lerp(currentL, targetL, Time.deltaTime * 16f);
            float newR = Mathf.Lerp(currentR, targetR, Time.deltaTime * 16f);

            vuMeterBarL.anchorMax = new Vector2(1, newL);
            vuMeterBarR.anchorMax = new Vector2(1, newR);
        }

        private string FormatTime(int frameIndex)
        {
            float sec = (float)frameIndex / NativeFPS;
            TimeSpan ts = TimeSpan.FromSeconds(sec);
            return string.Format("{0:00}:{1:00}.{2:00}", (int)ts.TotalMinutes, ts.Seconds, ts.Milliseconds / 10);
        }

        #endregion

        #region Saving Trimmed Clip (.LSC Only)

        /// <summary>
        /// Trims the loaded `.lsc` motion clip in working session memory to the active trim range
        /// without writing any `.lsc` file to the user's computer.
        /// Disk export only happens via "SAVE TRIMMED .LSC TO COMPUTER" or Coach UI Save.
        /// </summary>
        public void QuickSaveTrimmedLsc()
        {
            if (!HasClipLoaded || runtimeFrames == null || runtimeFrames.Count == 0)
            {
                ShowNotification("No .lsc clip loaded to trim.", 3f);
                return;
            }

            try
            {
                if (isPlaying) PauseClip();

                string title = clipTitleInput != null && !string.IsNullOrWhiteSpace(clipTitleInput.text)
                    ? clipTitleInput.text.Trim()
                    : (currentClip.metadata?.title ?? "Trimmed_Clip");

                string athlete = athleteNameInput != null && !string.IsNullOrWhiteSpace(athleteNameInput.text)
                    ? athleteNameInput.text.Trim()
                    : (currentClip.metadata?.athleteName ?? "Athlete");

                string notes = coachNotesInput != null ? coachNotesInput.text.Trim() : "";

                GetActiveTrimRange(out int startFrame, out int stopFrame);
                int activeCount = stopFrame - startFrame + 1;

                bool prevRun = hasDetectedRunSegment && detectedRunStartFrame >= startFrame && detectedRunEndFrame <= stopFrame;
                int runStart = prevRun ? Mathf.Clamp(detectedRunStartFrame - startFrame, 0, activeCount - 1) : 0;
                int runEnd = prevRun ? Mathf.Clamp(detectedRunEndFrame - startFrame, runStart, activeCount - 1) : 0;

                bool prevPrep = hasDetectedPrepSegment && detectedPrepStartFrame >= startFrame && detectedPrepEndFrame <= stopFrame;
                int prepStart = prevPrep ? Mathf.Clamp(detectedPrepStartFrame - startFrame, 0, activeCount - 1) : 0;
                int prepEnd = prevPrep ? Mathf.Clamp(detectedPrepEndFrame - startFrame, prepStart, activeCount - 1) : 0;

                bool prevKick = hasDetectedKickSegment && detectedKickStartFrame >= startFrame && detectedKickEndFrame <= stopFrame;
                int kickStart = prevKick ? Mathf.Clamp(detectedKickStartFrame - startFrame, 0, activeCount - 1) : 0;
                int kickEnd = prevKick ? Mathf.Clamp(detectedKickEndFrame - startFrame, kickStart, activeCount - 1) : 0;

                bool prevFollow = hasDetectedFollowSegment && detectedFollowStartFrame >= startFrame && detectedFollowEndFrame <= stopFrame;
                int followStart = prevFollow ? Mathf.Clamp(detectedFollowStartFrame - startFrame, 0, activeCount - 1) : 0;
                int followEnd = prevFollow ? Mathf.Clamp(detectedFollowEndFrame - startFrame, followStart, activeCount - 1) : 0;

                bool prevPopupFlag = ShowStagesPopupOnReturn;
                var prevDetectResult = LastAutoDetectResult;
                bool prevUserAutoDetect = hasUserTriggeredAutoDetect;

                LeSoCoClip trimmedClip = CreateTrimmedClipInstance(title, athlete, notes);
                if (trimmedClip == null)
                {
                    ShowNotification("Failed to trim .lsc clip.", 4f);
                    return;
                }

                // Applying a trim in-session clears any prior disk path so it is NOT saved/overwritten on disk
                // until the user explicitly chooses "SAVE TRIMMED .LSC TO COMPUTER" or saves under Coach UI.
                loadedFilePath = "";
                InitializeWithClip(trimmedClip);

                if (prevRun || prevPrep || prevKick || prevFollow)
                {
                    hasDetectedRunSegment = prevRun;
                    detectedRunStartFrame = runStart;
                    detectedRunEndFrame = runEnd;
                    hasDetectedPrepSegment = prevPrep;
                    detectedPrepStartFrame = prepStart;
                    detectedPrepEndFrame = prepEnd;
                    hasDetectedKickSegment = prevKick;
                    detectedKickStartFrame = kickStart;
                    detectedKickEndFrame = kickEnd;
                    hasDetectedFollowSegment = prevFollow;
                    detectedFollowStartFrame = followStart;
                    detectedFollowEndFrame = followEnd;
                    hasUserTriggeredAutoDetect = prevUserAutoDetect;
                    ShowStagesPopupOnReturn = prevPopupFlag;
                    LastAutoDetectResult = prevDetectResult;
                    RebuildTimelinePoseMarkers();
                }

                hasTrimmedClipInEditor = true;
                hasUserSavedTrimmedClip = false;
                savedTrimmedClip = trimmedClip;
                savedTrimmedClipPath = "";

                ActiveSessionClip = trimmedClip;
                ActiveSessionClipPath = "";

                bool isCoach = ActiveSessionClipSource == "Coach Standard" ||
                               (trimmedClip.metadata != null && trimmedClip.metadata.isCoachStandard) ||
                               SessionActiveMode == "Coach";
                if (isCoach)
                {
                    SessionCoachClip = trimmedClip;
                    SessionCoachClipPath = "";
                    LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearCoachAutoDetectHandoff();
                }
                else
                {
                    SessionTraineeClip = trimmedClip;
                    SessionTraineeClipPath = "";
                    LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearTraineeAutoDetectHandoff();
                }

                float trimmedSec = (float)activeCount / Mathf.Max(1f, NativeFPS);
                ShowNotification($"Motion trimmed to {activeCount}f ({trimmedSec:F2}s) in session (not saved to computer yet).", 4.5f);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VideoEditorController] QuickSaveTrimmedLsc error: {ex.Message}");
                ShowNotification($"Error trimming clip: {ex.Message}", 4f);
            }
        }

        /// <summary>
        /// Prompts the user with the native OS File Dialog to save the trimmed .lsc motion clip to any folder on their computer.
        /// </summary>
        public void PromptSaveTrimmedLscToComputer()
        {
            PromptSaveTrimmedLsc();
        }

        /// <summary>
        /// Slices the loaded `.lsc` clip to [trimInFrame, trimOutFrame], recalibrates timestamps,
        /// preserves valid key poses/annotations, and prompts the user to enter trial metadata and save as a new `.lsc` file.
        /// </summary>
        public void PromptSaveTrimmedLsc()
        {
            if (!HasClipLoaded)
            {
                ShowNotification("No .lsc clip loaded to save.", 3f);
                return;
            }

            if (isFileDialogOpen || MotionSaveInfoDialog.IsOpen || (Time.unscaledTime - lastFileDialogTime) < 0.4f)
            {
                return;
            }

            string initialTitle = clipTitleInput != null && !string.IsNullOrWhiteSpace(clipTitleInput.text)
                ? clipTitleInput.text.Trim()
                : (currentClip.metadata?.title ?? "Trimmed_Clip");

            string initialAthlete = athleteNameInput != null && !string.IsNullOrWhiteSpace(athleteNameInput.text)
                ? athleteNameInput.text.Trim()
                : (currentClip.metadata?.athleteName ?? "Athlete");

            bool isCoach = currentClip != null && currentClip.metadata != null && currentClip.metadata.isCoachStandard;

            MotionSaveInfoDialog.Show(
                currentClip,
                isCoach,
                initialTitle,
                initialAthlete,
                onConfirm: (TrialSaveMetadata trialMeta) =>
                {
                    ExecuteSaveTrimmedAfterDialog(trialMeta);
                },
                onCancel: () =>
                {
                    ShowNotification("Save cancelled.", 2.5f);
                });
        }

        private void ExecuteSaveTrimmedAfterDialog(TrialSaveMetadata trialMeta)
        {
            isFileDialogOpen = true;
            lastFileDialogTime = Time.unscaledTime;

            try
            {
                string resolvedTitle = (trialMeta != null && !string.IsNullOrWhiteSpace(trialMeta.trialName))
                    ? trialMeta.trialName.Trim()
                    : (trialMeta != null ? trialMeta.BuildFormattedTrialName() : "PK_EXP01_S01_NAT_R_UR_T03_v1.0");

                string resolvedAthlete = (trialMeta != null && !string.IsNullOrWhiteSpace(trialMeta.participantPseudonym))
                    ? trialMeta.participantPseudonym.Trim()
                    : (currentClip.metadata?.athleteName ?? "Athlete");

                if (clipTitleInput != null) clipTitleInput.SetTextWithoutNotify(resolvedTitle);
                if (athleteNameInput != null) athleteNameInput.SetTextWithoutNotify(resolvedAthlete);

                string notes = coachNotesInput != null ? coachNotesInput.text.Trim() : "";

                string defaultName = resolvedTitle.EndsWith(".lsc", StringComparison.OrdinalIgnoreCase)
                    ? resolvedTitle
                    : $"{resolvedTitle}.lsc";
                string defaultDir = MotionSerializer.GetDefaultDirectory();

                // Native Save Dialog: strictly .lsc extension
                string savePath = FileDialogHelper.SaveFile(
                    "Save Trimmed LeSoCo Motion Clip to Computer (.lsc)",
                    defaultDir,
                    defaultName,
                    "lsc",
                    "LeSoCo Motion Clip (*.lsc)"
                );

                if (string.IsNullOrEmpty(savePath)) return;

                // Ensure destination path ends with .lsc
                if (!savePath.EndsWith(SUPPORTED_EXTENSION, StringComparison.OrdinalIgnoreCase))
                {
                    savePath += SUPPORTED_EXTENSION;
                }

                bool success = TrimAndSaveLscClip(savePath, resolvedTitle, resolvedAthlete, notes, trialMeta);
                if (success)
                {
                    loadedFilePath = savePath;
                    ActiveSessionClipPath = savePath;
                    ShowNotification($"Trimmed .lsc saved to computer:\n{Path.GetFileName(savePath)}", 4.5f);
                }
                else
                {
                    ShowNotification("Failed to save trimmed .lsc clip.", 4f);
                }
            }
            finally
            {
                isFileDialogOpen = false;
                lastFileDialogTime = Time.unscaledTime;
            }
        }

        public bool TrimAndSaveLscClip(string destinationPath, string title, string athlete, string notes, TrialSaveMetadata trialMeta = null)
        {
            try
            {
                LeSoCoClip trimmedClip = CreateTrimmedClipInstance(title, athlete, notes);
                if (trimmedClip == null) return false;

                if (trialMeta != null && trimmedClip.metadata != null)
                {
                    trimmedClip.metadata.trialMetadata = trialMeta.Clone();
                }

                bool saved = MotionSerializer.SaveClipToFile(trimmedClip, destinationPath, prettyPrint: true);
                if (saved)
                {
                    hasUserSavedTrimmedClip = true;
                    savedTrimmedClip = trimmedClip;
                    savedTrimmedClipPath = destinationPath;
                    Debug.Log($"[VideoEditorController] Trimmed clip saved to {destinationPath} ({trimmedClip.metadata.frameCount} frames).");
                }
                return saved;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VideoEditorController] Error saving trimmed .lsc clip: {ex.Message}");
                return false;
            }
        }

        private LeSoCoClip CreateTrimmedClipInstance(string title, string athlete, string notes)
        {
            if (runtimeFrames == null || runtimeFrames.Count == 0) return null;

            int start = Mathf.Clamp(trimInFrame, 0, runtimeFrames.Count - 1);
            int end = Mathf.Clamp(trimOutFrame, start, runtimeFrames.Count - 1);
            int count = end - start + 1;

            float fps = NativeFPS;
            float startOffsetTime = runtimeFrames[start].timeStamp;

            // 1. Slice polished runtime frames & normalize timestamps to t=0
            List<KinematicRingBuffer.FrameData> slicedPolished = new List<KinematicRingBuffer.FrameData>(count);
            for (int i = start; i <= end; i++)
            {
                var f = runtimeFrames[i].Clone();
                f.timeStamp = Mathf.Max(0f, f.timeStamp - startOffsetTime);
                slicedPolished.Add(f);
            }

            // 2. Slice raw runtime frames if present
            List<KinematicRingBuffer.FrameData> slicedRaw = null;
            if (rawRuntimeFrames != null && rawRuntimeFrames.Count == runtimeFrames.Count)
            {
                slicedRaw = new List<KinematicRingBuffer.FrameData>(count);
                for (int i = start; i <= end; i++)
                {
                    var f = rawRuntimeFrames[i].Clone();
                    f.timeStamp = Mathf.Max(0f, f.timeStamp - startOffsetTime);
                    slicedRaw.Add(f);
                }
            }

            // 3. New Metadata
            ClipMetadata meta = new ClipMetadata
            {
                title = title,
                athleteName = athlete,
                coachName = currentClip?.metadata?.coachName ?? "Coach",
                isCoachStandard = currentClip?.metadata?.isCoachStandard ?? false,
                referenceCoachClip = currentClip?.metadata?.referenceCoachClip ?? "",
                sensorMode = currentClip?.metadata?.sensorMode ?? "mocopi_12_sensor",
                sensorCount = currentClip?.metadata?.sensorCount ?? 12,
                skeleton = currentClip?.metadata?.skeleton ?? "UnityHumanoid",
                avatarName = currentClip?.metadata?.avatarName ?? "Standard_Player",
                appVersion = "LeSoCo_v4.0.0",
                fps = fps,
                frameCount = count,
                durationSeconds = (float)count / fps,
                polishNotes = !string.IsNullOrEmpty(notes) ? notes : $"Trimmed [{start}..{end}] from {currentClip?.metadata?.title ?? "original"}",
                dateRecorded = currentClip?.metadata?.dateRecorded ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                dateModified = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                trialMetadata = currentClip?.metadata?.trialMetadata != null ? currentClip.metadata.trialMetadata.Clone() : null
            };

            // 4. Sliced Key Poses
            List<KeyPoseData> trimmedPoses = new List<KeyPoseData>();
            HashSet<int> retainedPoseIDs = new HashSet<int>();
            if (currentClip?.keyPoses != null)
            {
                foreach (var pose in currentClip.keyPoses)
                {
                    if (pose != null && pose.frameIndex >= start && pose.frameIndex <= end)
                    {
                        var pClone = pose.Clone();
                        pClone.frameIndex -= start;
                        pClone.timeStamp = Mathf.Max(0f, pClone.timeStamp - startOffsetTime);
                        trimmedPoses.Add(pClone);
                        retainedPoseIDs.Add(pClone.poseID);
                    }
                }
            }

            // 5. Sliced Spatial Annotations
            List<SpatialAnnotation> trimmedAnnos = new List<SpatialAnnotation>();
            if (currentClip?.annotations != null)
            {
                float endTime = runtimeFrames[end].timeStamp;
                foreach (var anno in currentClip.annotations)
                {
                    if (anno == null) continue;

                    bool keep = false;
                    if (anno.keyPoseID >= 0)
                    {
                        keep = retainedPoseIDs.Contains(anno.keyPoseID);
                    }
                    else if (anno.frameIndex >= start && anno.frameIndex <= end)
                    {
                        keep = true;
                    }
                    else if (anno.timeStamp > 0f && anno.timeStamp >= startOffsetTime && anno.timeStamp <= endTime)
                    {
                        keep = true;
                    }

                    if (keep)
                    {
                        var aClone = anno.Clone();
                        aClone.frameIndex = Mathf.Clamp(aClone.frameIndex - start, 0, Mathf.Max(0, count - 1));
                        aClone.timeStamp = Mathf.Max(0f, aClone.timeStamp - startOffsetTime);
                        trimmedAnnos.Add(aClone);
                    }
                }

                for (int i = 0; i < trimmedAnnos.Count; i++)
                {
                    trimmedAnnos[i].tagID = i + 1;
                }
            }

            return LeSoCoClip.CreateFromBuffer(slicedPolished, meta, slicedRaw, trimmedPoses, trimmedAnnos);
        }

        #endregion

        #region Viewport Kinematic Rendering

        private void EvaluateFrame(int frameIdx)
        {
            if (runtimeFrames == null || frameIdx < 0 || frameIdx >= runtimeFrames.Count) return;

            KinematicRingBuffer.FrameData frame = runtimeFrames[frameIdx];

            // Pose 3D Humanoid Pelé Avatar
            if (avatarAnimator != null)
            {
                ApplyFrameToAvatar(frame, avatarAnimator);
            }
        }

        private void ApplyFrameToAvatar(KinematicRingBuffer.FrameData frame, Animator anim)
        {
            if (frame == null || anim == null) return;

            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips != null && frame.hipPosition != Vector3.zero)
            {
                hips.localPosition = frame.hipPosition;
            }

            if (frame.boneRotations != null)
            {
                foreach (var kvp in frame.boneRotations)
                {
                    Transform bone = anim.GetBoneTransform(kvp.Key);
                    if (bone != null)
                    {
                        bone.localRotation = kvp.Value;
                    }
                }
            }

            if (hips != null)
            {
                EnforceGroundContact(anim, hips);
            }
        }

        private void EnforceGroundContact(Animator anim, Transform hips)
        {
            Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
            Transform rToes = anim.GetBoneTransform(HumanBodyBones.RightToes);

            float groundLevel = 0f;
            float footHeightOffset = 0.08f;
            float toeHeightOffset = 0.025f;

            float lowestContact = float.MaxValue;
            if (lFoot != null) lowestContact = Mathf.Min(lowestContact, lFoot.position.y - footHeightOffset);
            if (rFoot != null) lowestContact = Mathf.Min(lowestContact, rFoot.position.y - footHeightOffset);
            if (lToes != null) lowestContact = Mathf.Min(lowestContact, lToes.position.y - toeHeightOffset);
            if (rToes != null) lowestContact = Mathf.Min(lowestContact, rToes.position.y - toeHeightOffset);

            if (lowestContact < groundLevel)
            {
                float penetration = groundLevel - lowestContact;
                hips.position += Vector3.up * penetration;
            }
        }

        private void RenderMonitorFrame(KinematicRingBuffer.FrameData frame, int frameIdx)
        {
            if (monitorTexture == null) return;

            // Clear to dark obsidian canvas
            monitorTexture.SetPixels(clearPixels);

            // Draw grid guidelines
            DrawPitchGrid();

            // Draw athletic kinematic stick-figure from humanoid hip / foot coordinates
            DrawKinematicSkeleton(frame);

            monitorTexture.Apply();
        }

        private void DrawPitchGrid()
        {
            Color gridColor = new Color(0.12f, 0.17f, 0.24f, 0.7f);
            Color horizonColor = new Color(0.18f, 0.25f, 0.35f, 0.9f);

            // Ground horizon line
            int groundY = 160;
            DrawLine(30, groundY, TEX_WIDTH - 30, groundY, horizonColor, 2);

            // Perspective perspective grid lines
            for (int x = 60; x < TEX_WIDTH; x += 90)
            {
                DrawLine(x, groundY, (int)Mathf.Lerp(x, TEX_WIDTH / 2f, 0.6f), 30, gridColor, 1);
            }
        }

        private void DrawKinematicSkeleton(KinematicRingBuffer.FrameData frame)
        {
            int cx = TEX_WIDTH / 2;
            int groundY = 160;

            // Scale factor to map meters to pixels
            float scale = 190f;

            // Hip position
            Vector3 hip = frame.hipPosition != Vector3.zero ? frame.hipPosition : new Vector3(0, 0.95f, 0);
            int hipX = cx + (int)(hip.x * scale);
            int hipY = groundY + (int)(hip.y * scale);

            // Spine & Head
            int spineY = hipY + 50;
            int headY = spineY + 45;

            // Feet & Knees
            Vector3 rFoot = frame.rightFootPos != Vector3.zero ? frame.rightFootPos : new Vector3(0.15f, 0.05f, 0);
            Vector3 rKnee = frame.rightKneePos != Vector3.zero ? frame.rightKneePos : new Vector3(0.12f, 0.45f, 0);
            Vector3 lFoot = frame.leftFootPos != Vector3.zero ? frame.leftFootPos : new Vector3(-0.15f, 0.05f, 0);
            Vector3 lKnee = frame.leftKneePos != Vector3.zero ? frame.leftKneePos : new Vector3(-0.12f, 0.45f, 0);

            int rFootX = cx + (int)(rFoot.x * scale);
            int rFootY = groundY + (int)(rFoot.y * scale);
            int rKneeX = cx + (int)(rKnee.x * scale);
            int rKneeY = groundY + (int)(rKnee.y * scale);

            int lFootX = cx + (int)(lFoot.x * scale);
            int lFootY = groundY + (int)(lFoot.y * scale);
            int lKneeX = cx + (int)(lKnee.x * scale);
            int lKneeY = groundY + (int)(lKnee.y * scale);

            // Draw limbs with high-contrast sports cyan/gold
            Color torsoColor = ModernUITheme.TextAccentCyan;
            Color rightLimbColor = ModernUITheme.TextAccentMint;  // Right side (Kicking leg)
            Color leftLimbColor = ModernUITheme.TextAccentGold;   // Left side (Plant leg)
            Color jointColor = Color.white;

            // Torso
            DrawLine(hipX, hipY, hipX, spineY, torsoColor, 4);
            DrawLine(hipX, spineY, hipX, headY, torsoColor, 3);
            DrawCircle(hipX, headY, 14, torsoColor);

            // Right Leg
            DrawLine(hipX, hipY, rKneeX, rKneeY, rightLimbColor, 4);
            DrawLine(rKneeX, rKneeY, rFootX, rFootY, rightLimbColor, 4);
            DrawCircle(rKneeX, rKneeY, 5, jointColor);
            DrawCircle(rFootX, rFootY, 6, rightLimbColor);

            // Left Leg
            DrawLine(hipX, hipY, lKneeX, lKneeY, leftLimbColor, 4);
            DrawLine(lKneeX, lKneeY, lFootX, lFootY, leftLimbColor, 4);
            DrawCircle(lKneeX, lKneeY, 5, jointColor);
            DrawCircle(lFootX, lFootY, 6, leftLimbColor);

            // Arms (Swing balance)
            int shoulderY = spineY + 10;
            int rHandX = hipX + 45; int rHandY = spineY - 15;
            int lHandX = hipX - 45; int lHandY = spineY - 15;
            DrawLine(hipX, shoulderY, rHandX, rHandY, rightLimbColor, 3);
            DrawLine(hipX, shoulderY, lHandX, lHandY, leftLimbColor, 3);
            DrawCircle(rHandX, rHandY, 4, jointColor);
            DrawCircle(lHandX, lHandY, 4, jointColor);
        }

        private void DrawLine(int x0, int y0, int x1, int y1, Color col, int thickness)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy, e2;

            while (true)
            {
                DrawBrush(x0, y0, col, thickness);
                if (x0 == x1 && y0 == y1) break;
                e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        private void DrawCircle(int cx, int cy, int radius, Color col)
        {
            int r2 = radius * radius;
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    if (x * x + y * y <= r2)
                    {
                        SetPixelSafe(cx + x, cy + y, col);
                    }
                }
            }
        }

        private void DrawBrush(int cx, int cy, Color col, int thickness)
        {
            int half = thickness / 2;
            for (int y = -half; y <= half; y++)
            {
                for (int x = -half; x <= half; x++)
                {
                    SetPixelSafe(cx + x, cy + y, col);
                }
            }
        }

        private void SetPixelSafe(int x, int y, Color col)
        {
            if (x >= 0 && x < TEX_WIDTH && y >= 0 && y < TEX_HEIGHT)
            {
                monitorTexture.SetPixel(x, y, col);
            }
        }

        #endregion

        #region Sample .LSC Generator

        private LeSoCoClip CreateSampleSoccerDrillClip()
        {
            int count = 180;
            float fps = 60f;
            float dt = 1f / fps;
            var frames = new List<KinematicRingBuffer.FrameData>(count);

            for (int i = 0; i < count; i++)
            {
                float t = i * dt;
                float progress = (float)i / count;

                var f = new KinematicRingBuffer.FrameData
                {
                    timeStamp = t,
                    hipPosition = new Vector3(0f, 0.95f + Mathf.Sin(progress * Mathf.PI * 4f) * 0.03f, progress * 2.2f)
                };
                f.rightHipPos = f.hipPosition;

                // Run up (0..0.4) -> Windup (0.4..0.6) -> Impact strike (0.6) -> Follow-through (0.6..1.0)
                float strikePhase = Mathf.InverseLerp(0.35f, 0.70f, progress);
                float kickSwing = Mathf.Sin(strikePhase * Mathf.PI);

                f.rightKneePos = f.hipPosition + new Vector3(0.14f, -0.42f, kickSwing * 0.25f);
                f.rightFootPos = f.rightKneePos + new Vector3(0.04f, -0.42f, kickSwing * 0.50f);

                f.leftKneePos = f.hipPosition + new Vector3(-0.14f, -0.44f, -kickSwing * 0.15f);
                f.leftFootPos = f.leftKneePos + new Vector3(-0.02f, -0.44f, -kickSwing * 0.20f);

                f.boneRotations[HumanBodyBones.Hips] = Quaternion.identity;
                f.boneRotations[HumanBodyBones.Spine] = Quaternion.Euler(6f, 0f, 0f);
                f.boneRotations[HumanBodyBones.RightUpperLeg] = Quaternion.Euler(-kickSwing * 65f, 0f, 0f);
                f.boneRotations[HumanBodyBones.RightLowerLeg] = Quaternion.Euler(kickSwing * 80f, 0f, 0f);
                f.boneRotations[HumanBodyBones.LeftUpperLeg] = Quaternion.Euler(kickSwing * 20f, 0f, 0f);
                f.boneRotations[HumanBodyBones.LeftLowerLeg] = Quaternion.Euler(-kickSwing * 15f, 0f, 0f);

                frames.Add(f);
            }

            ClipMetadata meta = new ClipMetadata
            {
                title = "Sample_Instep_Kick",
                athleteName = "Demo_Athlete",
                coachName = "Coach_Brian",
                fps = fps,
                durationSeconds = (float)count / fps,
                frameCount = count,
                sensorMode = "mocopi_12_sensor",
                dateRecorded = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                polishNotes = "Procedural instep kick motion sample"
            };

            return LeSoCoClip.CreateFromBuffer(frames, meta);
        }

        #endregion

        #region Navigation & UI Polish

        /// <summary>
        /// Packages any edited or trimmed motion from the Video Editor and saves it into session handoff
        /// so that the calling coach session resumes seamlessly with the edited motion without starting a new session.
        /// </summary>
        public void PrepareEditedMotionHandoff()
        {
            try
            {
                if (HasClipLoaded && runtimeFrames != null && runtimeFrames.Count > 0)
                {
                    string title = clipTitleInput != null && !string.IsNullOrWhiteSpace(clipTitleInput.text)
                        ? clipTitleInput.text.Trim()
                        : (!string.IsNullOrEmpty(currentClip.metadata?.title) ? currentClip.metadata.title : "Edited_Motion");

                    string athlete = athleteNameInput != null && !string.IsNullOrWhiteSpace(athleteNameInput.text)
                        ? athleteNameInput.text.Trim()
                        : (!string.IsNullOrEmpty(currentClip.metadata?.athleteName) ? currentClip.metadata.athleteName : "Athlete");

                    string notes = coachNotesInput != null ? coachNotesInput.text.Trim() : "";

                    bool isTrimmed = (trimInFrame > 0 || trimOutFrame < runtimeFrames.Count - 1);

                    LeSoCoClip handoffClip;
                    string handoffPath;

                    if (isTrimmed)
                    {
                        if (hasUserSavedTrimmedClip && savedTrimmedClip != null && !string.IsNullOrEmpty(savedTrimmedClipPath))
                        {
                            // User manually saved the trimmed clip to disk via "SAVE TRIMMED .LSC TO COMPUTER"
                            handoffClip = savedTrimmedClip;
                            handoffPath = savedTrimmedClipPath;
                        }
                        else
                        {
                            // User trimmed the motion, but did not save to computer manually.
                            // Package the trimmed motion in working memory so returning to the coach screen
                            // and subsequently re-opening the editor will already have the trimmed motion.
                            // handoffPath is empty so NO file is automatically saved to disk!
                            handoffClip = CreateTrimmedClipInstance(title, athlete, notes);
                            handoffPath = "";
                            Debug.Log("[VideoEditorController] Trimmed motion packaged in working session memory (unsaved to disk).");
                        }
                    }
                    else
                    {
                        handoffClip = currentClip;
                        handoffPath = (hasTrimmedClipInEditor && string.IsNullOrEmpty(savedTrimmedClipPath)) ? "" : loadedFilePath;
                        if (handoffClip != null && handoffClip.metadata != null)
                        {
                            handoffClip.metadata.title = title;
                            handoffClip.metadata.athleteName = athlete;
                            handoffClip.metadata.polishNotes = notes;
                            handoffClip.metadata.dateModified = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        }
                    }

                    if (handoffClip != null)
                    {
                        ActiveSessionClip = handoffClip;
                        ActiveSessionClipPath = handoffPath;

                        bool isCoach = ActiveSessionClipSource == "Coach Standard" ||
                                       (handoffClip.metadata != null && handoffClip.metadata.isCoachStandard) ||
                                       SessionActiveMode == "Coach";

                        if (isCoach)
                        {
                            SessionCoachClip = handoffClip;
                            SessionCoachClipPath = handoffPath;
                            if (isTrimmed || hasTrimmedClipInEditor) LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearCoachAutoDetectHandoff();
                        }
                        else
                        {
                            SessionTraineeClip = handoffClip;
                            SessionTraineeClipPath = handoffPath;
                            if (isTrimmed || hasTrimmedClipInEditor) LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearTraineeAutoDetectHandoff();
                        }

                        // Persist to temp cache only (NEVER saves to user's recordings folder unless user clicked save)
                        PersistSessionHandoff(handoffClip, handoffPath);
                    }
                }

                IsReturningFromEditor = true;
                PlayerPrefs.SetInt(PREF_KEY_RETURNING_FROM_EDITOR, 1);
                if (ShowStagesPopupOnReturn)
                {
                    PlayerPrefs.SetInt(PREF_KEY_SHOW_STAGES_POPUP, 1);
                }
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VideoEditorController] PrepareEditedMotionHandoff error: {ex.Message}");
            }
        }

        public void ReturnToMainScene()
        {
            if (isReturningToMainScene) return;

            string targetScene = !string.IsNullOrEmpty(PreviousSceneName)
                ? PreviousSceneName
                : PlayerPrefs.GetString(PREF_KEY_PREVIOUS_SCENE, "");

            if (string.IsNullOrEmpty(targetScene) || targetScene == "VideoEditor")
            {
                targetScene = string.IsNullOrEmpty(mainSceneName) ? "LeSoCo_v4.0.0" : mainSceneName;
            }

            isReturningToMainScene = true;
            Debug.Log($"[VideoEditorController] Preparing edited motion handoff to return to: {targetScene}");

            // Package and persist edited motion so going back resumes session without starting new session
            PrepareEditedMotionHandoff();

            // Hide guide/tutorial overlay in Video Editor if open so it doesn't show during transition
            if (tutorialController != null)
            {
                tutorialController.DismissTutorialImmediate();
            }
            if (guideOverlayRoot != null)
            {
                guideOverlayRoot.SetActive(false);
            }

            // Ensure tutorial resume key is deleted so onboarding tutorial does not show up on return
            PlayerPrefs.DeleteKey(OnboardingTutorialController.PREF_KEY_RESUME_STEP);
            PlayerPrefs.Save();

            UpdateControlsInteractable(false);
            if (returnRoutine != null) StopCoroutine(returnRoutine);
            returnRoutine = StartCoroutine(ReturnWithLoadingScreenRoutine(targetScene));
        }

        private IEnumerator ReturnWithLoadingScreenRoutine(string targetScene)
        {
            // Ensure loading screen overlay is constructed and on top
            EnsureLoadingScreenExists();

            if (loadingScreenOverlay != null)
            {
                loadingScreenOverlay.transform.SetAsLastSibling();
                loadingScreenOverlay.SetActive(true);
            }

            string sceneDisplayName = targetScene;
            if (targetScene == "LeSoCo_v4.0.0" || targetScene == "LeSoCo_v1.3.10" || targetScene == "LeSoCo_v1.3.9" || targetScene == "LeSoCo_v1.3.8" || targetScene == "LeSoCo_v1.3.7" || targetScene == "LeSoCo_v1.3.6" || targetScene == "LeSoCo_v1.3.5" || targetScene == "LeSoCo_v1.3.4" || targetScene == "LeSoCo_v1.3.3" || targetScene == "LeSoCo_v1.3.2" || targetScene == "LeSoCo_v1.3.1" || targetScene == "LeSoCo_v1.2") sceneDisplayName = "Main Coach Session (LeSoCo v4.0.0)";
            else if (targetScene == "Tutorial_Level") sceneDisplayName = "Interactive Onboarding Level";
            else if (targetScene == "SampleScene") sceneDisplayName = "Sample Scene";

            if (loadingSceneTargetText != null)
            {
                loadingSceneTargetText.text = $"◀ Destination:  <b><color=#1D4ED8>{sceneDisplayName}</color></b>";
            }

            if (loadingPercentText != null) loadingPercentText.text = "0%";
            if (loadingStatusText != null) loadingStatusText.text = "Initializing session handoff...";
            if (loadingFillBar != null)
            {
                loadingFillBar.anchorMin = new Vector2(0f, 0f);
                loadingFillBar.anchorMax = new Vector2(0f, 1f);
                loadingFillBar.offsetMin = loadingFillBar.offsetMax = Vector2.zero;
            }
            if (loadingTopFillBar != null)
            {
                loadingTopFillBar.anchorMin = new Vector2(0f, 0f);
                loadingTopFillBar.anchorMax = new Vector2(0f, 1f);
                loadingTopFillBar.offsetMin = loadingTopFillBar.offsetMax = Vector2.zero;
            }

            // Fade in the loading screen overlay smoothly
            if (loadingCanvasGroup != null)
            {
                loadingCanvasGroup.alpha = 0f;
                float fadeIn = 0f;
                while (fadeIn < 0.22f)
                {
                    fadeIn += Time.unscaledDeltaTime;
                    loadingCanvasGroup.alpha = Mathf.Clamp01(fadeIn / 0.22f);
                    yield return null;
                }
                loadingCanvasGroup.alpha = 1f;
            }

            // Start asynchronous scene loading in background
            AsyncOperation asyncOp = null;
            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                asyncOp = SceneManager.LoadSceneAsync(targetScene);
            }
            else
            {
                Debug.LogWarning($"[VideoEditorController] Scene '{targetScene}' not found in Build Settings. Loading scene index 0.");
                asyncOp = SceneManager.LoadSceneAsync(0);
            }

            if (asyncOp != null)
            {
                asyncOp.allowSceneActivation = false;
            }

            float elapsed = 0f;
            const float minLoadDuration = 1.35f; // Ensures player gets a clear, noticeable loading screen

            while (elapsed < minLoadDuration || (asyncOp != null && asyncOp.progress < 0.89f))
            {
                elapsed += Time.unscaledDeltaTime;

                // Animate rotating spinner if present
                if (loadingSpinnerRect != null)
                {
                    loadingSpinnerRect.Rotate(0, 0, -320f * Time.unscaledDeltaTime);
                }

                float timeProgress = Mathf.Clamp01(elapsed / minLoadDuration);
                float realProgress = asyncOp != null ? Mathf.Clamp01(asyncOp.progress / 0.9f) : timeProgress;
                float displayProgress = Mathf.Min(timeProgress, realProgress);

                // Smoothly expand linear progress bars (responsive via anchorMax)
                if (loadingFillBar != null)
                {
                    loadingFillBar.anchorMin = new Vector2(0f, 0f);
                    loadingFillBar.anchorMax = new Vector2(displayProgress, 1f);
                    loadingFillBar.offsetMin = loadingFillBar.offsetMax = Vector2.zero;
                }
                if (loadingTopFillBar != null)
                {
                    loadingTopFillBar.anchorMin = new Vector2(0f, 0f);
                    loadingTopFillBar.anchorMax = new Vector2(displayProgress, 1f);
                    loadingTopFillBar.offsetMin = loadingTopFillBar.offsetMax = Vector2.zero;
                }

                int percent = Mathf.RoundToInt(displayProgress * 100f);
                if (loadingPercentText != null)
                {
                    loadingPercentText.text = $"{percent}%";
                }

                // Stage-based informative status updates
                if (loadingStatusText != null)
                {
                    if (displayProgress < 0.28f)
                    {
                        loadingStatusText.text = "Saving clip trim boundaries & freeing video buffers...";
                    }
                    else if (displayProgress < 0.62f)
                    {
                        loadingStatusText.text = "Unloading media pool & restoring coach tracking...";
                    }
                    else if (displayProgress < 0.90f)
                    {
                        loadingStatusText.text = "Rebinding humanoid 3D rig & mocopi IMU sensors...";
                    }
                    else
                    {
                        loadingStatusText.text = "Finalizing coach environment handoff...";
                    }
                }

                yield return null;
            }

            // Completed 100%
            if (loadingFillBar != null)
            {
                loadingFillBar.anchorMin = new Vector2(0f, 0f);
                loadingFillBar.anchorMax = new Vector2(1f, 1f);
                loadingFillBar.offsetMin = loadingFillBar.offsetMax = Vector2.zero;
            }
            if (loadingTopFillBar != null)
            {
                loadingTopFillBar.anchorMin = new Vector2(0f, 0f);
                loadingTopFillBar.anchorMax = new Vector2(1f, 1f);
                loadingTopFillBar.offsetMin = loadingTopFillBar.offsetMax = Vector2.zero;
            }
            if (loadingPercentText != null) loadingPercentText.text = "100%";
            if (loadingStatusText != null) loadingStatusText.text = "Ready! Entering Coach Session...";

            yield return new WaitForSecondsRealtime(0.2f);

            if (asyncOp != null)
            {
                asyncOp.allowSceneActivation = true;
            }
            else
            {
                SceneManager.LoadScene(targetScene);
            }
        }

        private void EnsureLoadingScreenExists()
        {
            if (loadingScreenOverlay != null) return;

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Transform existing = FindDeepChild(canvas.transform, "Loading_Screen_Overlay");
            if (existing != null)
            {
                loadingScreenOverlay = existing.gameObject;
                BindLoadingScreenReferences(existing);
                return;
            }

            TMP_FontAsset defaultFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            BuildRuntimeLoadingScreen(canvas.transform, defaultFont);
        }

        private void BindLoadingScreenReferences(Transform overlayT)
        {
            loadingCanvasGroup = overlayT.GetComponent<CanvasGroup>();

            Transform topFill = FindDeepChild(overlayT, "Fill_TopBar");
            if (topFill != null) loadingTopFillBar = topFill.GetComponent<RectTransform>();

            Transform cardT = FindDeepChild(overlayT, "Loading_Card");
            if (cardT != null)
            {
                var cr = cardT.GetComponent<RectTransform>();
                if (cr != null) cr.sizeDelta = new Vector2(460f, 138f);
            }

            Transform contT = FindDeepChild(overlayT, "Content_Container");
            if (contT != null)
            {
                var vlg = contT.GetComponent<VerticalLayoutGroup>();
                if (vlg != null)
                {
                    vlg.childControlWidth = true;
                    vlg.childControlHeight = true;
                    vlg.childForceExpandWidth = true;
                    vlg.childForceExpandHeight = false;
                }
            }

            Transform barBgT = FindDeepChild(overlayT, "Progress_Bar_Bg");
            if (barBgT != null)
            {
                RectTransform bbr = barBgT.GetComponent<RectTransform>();
                if (bbr != null) bbr.sizeDelta = new Vector2(bbr.sizeDelta.x, 6f);
                var le = barBgT.GetComponent<LayoutElement>();
                if (le == null) le = barBgT.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 6f;
                le.preferredHeight = 6f;
                le.flexibleHeight = 0f;
            }

            Transform spinner = FindDeepChild(overlayT, "Icon_Spinner");
            if (spinner != null) loadingSpinnerRect = spinner.GetComponent<RectTransform>();

            Transform dest = FindDeepChild(overlayT, "Target_Text");
            if (dest != null) loadingSceneTargetText = dest.GetComponent<TextMeshProUGUI>();

            Transform fill = FindDeepChild(overlayT, "Fill");
            if (fill != null) loadingFillBar = fill.GetComponent<RectTransform>();

            Transform status = FindDeepChild(overlayT, "Status_Text");
            if (status != null) loadingStatusText = status.GetComponent<TextMeshProUGUI>();

            Transform pct = FindDeepChild(overlayT, "Percent_Text");
            if (pct != null) loadingPercentText = pct.GetComponent<TextMeshProUGUI>();
        }

        private void BuildRuntimeLoadingScreen(Transform canvasT, TMP_FontAsset font)
        {
            // 1. Root Overlay (Dimmed Ambient Scrim)
            GameObject overlayGO = new GameObject("Loading_Screen_Overlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            overlayGO.transform.SetParent(canvasT, false);
            RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
            ovRect.anchorMin = Vector2.zero; ovRect.anchorMax = Vector2.one;
            ovRect.offsetMin = ovRect.offsetMax = Vector2.zero;

            Image ovImg = overlayGO.GetComponent<Image>();
            ovImg.color = new Color(0.06f, 0.08f, 0.12f, 0.70f); // Soft ambient backdrop
            ovImg.raycastTarget = true; // Blocks all clicks underneath while loading

            Canvas loadCanvas = overlayGO.AddComponent<Canvas>();
            loadCanvas.overrideSorting = true;
            loadCanvas.sortingOrder = 9999;
            overlayGO.AddComponent<GraphicRaycaster>();

            loadingCanvasGroup = overlayGO.GetComponent<CanvasGroup>();
            loadingCanvasGroup.alpha = 1f;

            // 2. Sleek Top-Edge Loading Bar
            GameObject topTrackGO = new GameObject("Top_Loading_Track", typeof(RectTransform), typeof(Image));
            topTrackGO.transform.SetParent(overlayGO.transform, false);
            RectTransform ttRect = topTrackGO.GetComponent<RectTransform>();
            ttRect.anchorMin = new Vector2(0f, 1f);
            ttRect.anchorMax = new Vector2(1f, 1f);
            ttRect.pivot = new Vector2(0.5f, 1f);
            ttRect.anchoredPosition = Vector2.zero;
            ttRect.sizeDelta = new Vector2(0f, 4f);
            topTrackGO.GetComponent<Image>().color = new Color(0.88f, 0.90f, 0.94f, 0.6f);

            GameObject topFillGO = new GameObject("Fill_TopBar", typeof(RectTransform), typeof(Image));
            topFillGO.transform.SetParent(topTrackGO.transform, false);
            RectTransform tfRect = topFillGO.GetComponent<RectTransform>();
            tfRect.anchorMin = new Vector2(0f, 0f);
            tfRect.anchorMax = new Vector2(0f, 1f);
            tfRect.pivot = new Vector2(0f, 0.5f);
            tfRect.offsetMin = tfRect.offsetMax = Vector2.zero;
            topFillGO.GetComponent<Image>().color = new Color(0.18f, 0.48f, 0.95f, 1f);
            loadingTopFillBar = tfRect;

            // 3. Central Modern Modal Card (Exact theme & style matching the reference picture)
            GameObject cardGO = new GameObject("Loading_Card", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
            cardGO.transform.SetParent(overlayGO.transform, false);
            RectTransform cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(460f, 138f);

            // Clean white/light card surface matching reference image background
            cardGO.GetComponent<Image>().color = new Color(0.985f, 0.988f, 1.0f, 1f);

            var outline = cardGO.GetComponent<Outline>();
            outline.effectColor = new Color(0.84f, 0.88f, 0.94f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);

            var shadow = cardGO.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.16f);
            shadow.effectDistance = new Vector2(0f, -4f);

            // Card Content Vertical Stack
            GameObject contentGO = new GameObject("Content_Container", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGO.transform.SetParent(cardGO.transform, false);
            RectTransform cRect = contentGO.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero; cRect.anchorMax = Vector2.one;
            cRect.offsetMin = new Vector2(22, 16); cRect.offsetMax = new Vector2(-22, -16);

            var cvlg = contentGO.GetComponent<VerticalLayoutGroup>();
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = true;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;
            cvlg.spacing = 10f;

            // Row 1: Header (Title + Percentage)
            GameObject headerRow = new GameObject("Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            headerRow.transform.SetParent(contentGO.transform, false);
            var hle = GetOrAddLayoutElement(headerRow);
            hle.minHeight = 24f;
            hle.preferredHeight = 24f;
            hle.flexibleHeight = 0f;

            var hhlg = headerRow.GetComponent<HorizontalLayoutGroup>();
            hhlg.childControlWidth = false; hhlg.childControlHeight = true;
            hhlg.childForceExpandWidth = false; hhlg.childForceExpandHeight = true;
            hhlg.childAlignment = TextAnchor.MiddleLeft;
            hhlg.spacing = 10f;

            // Title
            GameObject titleTextGO = CreateRuntimeText("Title_Text", "Returning to Coach Session", headerRow.transform, 15, new Color(0.08f, 0.12f, 0.22f), font);
            var titleTMP = titleTextGO.GetComponent<TextMeshProUGUI>();
            titleTMP.fontStyle = FontStyles.Bold;
            titleTextGO.GetComponent<RectTransform>().sizeDelta = new Vector2(340f, 24f);

            // Percentage Readout
            GameObject pctGO = CreateRuntimeText("Percent_Text", "0%", headerRow.transform, 13, new Color(0.18f, 0.48f, 0.95f), font);
            pctGO.GetComponent<RectTransform>().sizeDelta = new Vector2(65f, 24f);
            var pctTMP = pctGO.GetComponent<TextMeshProUGUI>();
            pctTMP.alignment = TextAlignmentOptions.Right;
            pctTMP.fontStyle = FontStyles.Bold;
            loadingPercentText = pctTMP;

            // Row 2: Destination Subtitle
            GameObject destText = CreateRuntimeText("Target_Text", "◀ Destination: Main Coach Session (LeSoCo v4.0.0)", contentGO.transform, 11, new Color(0.40f, 0.48f, 0.60f), font);
            var dle = GetOrAddLayoutElement(destText);
            dle.minHeight = 18f;
            dle.preferredHeight = 18f;
            dle.flexibleHeight = 0f;
            loadingSceneTargetText = destText.GetComponent<TextMeshProUGUI>();

            // Row 3: THE PROGRESS BAR (Slender 6px height matching picture 2)
            // Track background: RGB(224, 230, 240) -> new Color(0.88f, 0.90f, 0.94f)
            GameObject barBgGO = new GameObject("Progress_Bar_Bg", typeof(RectTransform), typeof(Image));
            barBgGO.transform.SetParent(contentGO.transform, false);
            RectTransform barBgRect = barBgGO.GetComponent<RectTransform>();
            barBgRect.sizeDelta = new Vector2(0f, 6f);

            var ble = GetOrAddLayoutElement(barBgGO);
            ble.minHeight = 6f;
            ble.preferredHeight = 6f;
            ble.flexibleHeight = 0f;
            barBgGO.GetComponent<Image>().color = new Color(0.88f, 0.90f, 0.94f, 1f);

            // Active Fill: RGB(46, 122, 242) -> new Color(0.18f, 0.48f, 0.95f)
            GameObject fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGO.transform.SetParent(barBgGO.transform, false);
            RectTransform fRect = fillGO.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0f, 0f);
            fRect.anchorMax = new Vector2(0f, 1f);
            fRect.pivot = new Vector2(0f, 0.5f);
            fRect.offsetMin = fRect.offsetMax = Vector2.zero;
            fillGO.GetComponent<Image>().color = new Color(0.18f, 0.48f, 0.95f, 1f);
            loadingFillBar = fRect;

            // Row 4: Status updates
            GameObject statusGO = CreateRuntimeText("Status_Text", "Preparing session handoff...", contentGO.transform, 10, new Color(0.48f, 0.55f, 0.66f), font);
            var sle = GetOrAddLayoutElement(statusGO);
            sle.minHeight = 16f;
            sle.preferredHeight = 16f;
            sle.flexibleHeight = 0f;
            loadingStatusText = statusGO.GetComponent<TextMeshProUGUI>();

            loadingScreenOverlay = overlayGO;
            loadingScreenOverlay.SetActive(false); // Initially hidden
        }

        public void UpdateControlsInteractable(bool interactable)
        {
            if (playPauseButton != null) playPauseButton.interactable = interactable;
            if (stepBackButton != null) stepBackButton.interactable = interactable;
            if (stepForwardButton != null) stepForwardButton.interactable = interactable;
            if (jumpInButton != null) jumpInButton.interactable = interactable;
            if (jumpOutButton != null) jumpOutButton.interactable = interactable;
            if (prevStageButton != null) prevStageButton.interactable = interactable;
            if (nextStageButton != null) nextStageButton.interactable = interactable;
            if (cutStartButton != null) cutStartButton.interactable = interactable;
            if (cutEndButton != null) cutEndButton.interactable = interactable;
            if (markInButton != null) markInButton.interactable = interactable;
            if (markOutButton != null) markOutButton.interactable = interactable;
            if (resetTrimButton != null) resetTrimButton.interactable = interactable;
            if (autoDetectStagesButton != null) autoDetectStagesButton.interactable = interactable;
            if (saveTrimmedLscButton != null) saveTrimmedLscButton.interactable = interactable;
            if (saveTrimmedToComputerButton != null) saveTrimmedToComputerButton.interactable = interactable;
            if (timelineSlider != null) timelineSlider.interactable = interactable;
        }

        private void UpdatePlayPauseButtonVisuals(bool playing)
        {
            if (playPauseButton != null)
            {
                Sprite icon = playing ? ModernUITheme.GetVectorPauseSprite() : ModernUITheme.GetVectorPlaySprite();
                string label = playing ? "PAUSE" : "PLAY";
                AttachOrUpdateButtonIcon(playPauseButton.gameObject, icon, Color.white, label, Color.white, 13f, 6f, 12);
                playPauseButtonText = playPauseButton.GetComponentInChildren<TextMeshProUGUI>();

                var img = playPauseButton.GetComponent<Image>();
                if (img != null) img.color = playing ? ModernUITheme.BtnPause : ModernUITheme.BtnPlay;
            }
            else if (playPauseButtonText != null)
            {
                playPauseButtonText.text = playing ? "PAUSE" : "PLAY";
            }
        }

        public void ShowNotification(string message, float duration = 3.5f)
        {
            if (statusNotificationText == null) return;

            statusNotificationText.text = message;
            if (notificationCoroutine != null) StopCoroutine(notificationCoroutine);
            notificationCoroutine = StartCoroutine(ClearNotificationRoutine(duration));
        }

        private IEnumerator ClearNotificationRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (statusNotificationText != null)
            {
                statusNotificationText.text = "Ready. (.LSC clips only)";
            }
        }

        public void ToggleGuideOverlay()
        {
            if (isPlaying)
            {
                PauseClip();
            }

            EnsureTutorialController();
            if (tutorialController != null)
            {
                tutorialController.ToggleTutorial();
                return;
            }

            EnsureGuideOverlayExists();
            if (guideOverlayRoot != null)
            {
                bool nextState = !guideOverlayRoot.activeSelf;
                guideOverlayRoot.SetActive(nextState);
                if (nextState)
                {
                    guideOverlayRoot.transform.SetAsLastSibling();
                }
            }
        }

        public void EnsureTutorialController()
        {
            if (tutorialController == null)
            {
                tutorialController = GetComponent<VideoEditorTutorialController>();
                if (tutorialController == null)
                {
                    tutorialController = gameObject.AddComponent<VideoEditorTutorialController>();
                }
            }
        }

        public void EnsureGuideOverlayExists()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (guideOverlayRoot == null)
            {
                Transform existing = FindDeepChild(canvas.transform, "VideoEditor_Guide_Overlay");
                if (existing != null)
                {
                    guideOverlayRoot = existing.gameObject;
                    return;
                }

                TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

                // Overlay Scrim
                guideOverlayRoot = new GameObject("VideoEditor_Guide_Overlay", typeof(RectTransform), typeof(Image));
                guideOverlayRoot.transform.SetParent(canvas.transform, false);
                guideOverlayRoot.transform.SetAsLastSibling();
                RectTransform rootRect = guideOverlayRoot.GetComponent<RectTransform>();
                rootRect.anchorMin = Vector2.zero; rootRect.anchorMax = Vector2.one;
                rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
                guideOverlayRoot.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.07f, 0.85f);

                // Modal Card
                GameObject cardGO = new GameObject("Card_Guide", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
                cardGO.transform.SetParent(guideOverlayRoot.transform, false);
                RectTransform cardRect = cardGO.GetComponent<RectTransform>();
                cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
                cardRect.anchoredPosition = Vector2.zero;
                cardRect.sizeDelta = new Vector2(680f, 540f);
                cardGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
                ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

                VerticalLayoutGroup vlg = cardGO.GetComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(28, 28, 22, 22);
                vlg.spacing = 14f;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                // Header
                GameObject headerGO = new GameObject("Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                headerGO.transform.SetParent(cardGO.transform, false);
                headerGO.GetComponent<LayoutElement>().minHeight = 36f;
                var hHLG = headerGO.GetComponent<HorizontalLayoutGroup>();
                hHLG.childControlWidth = true; hHLG.childControlHeight = true;
                hHLG.childForceExpandWidth = false; hHLG.childForceExpandHeight = false;

                GameObject titleGO = CreateRuntimeText("Title", "MOTION VIDEO EDITOR GUIDE & SHORTCUTS", headerGO.transform, 16, ModernUITheme.TextAccentCyan, font);
                titleGO.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
                titleGO.GetComponent<LayoutElement>().flexibleWidth = 1f;

                GameObject closeBtnGO = CreateRuntimeButton("Btn_CloseGuide", "\u00D7", headerGO.transform, new Vector2(32, 32), ModernUITheme.ResolveCardBg, font);
                var closeBtnTMP = closeBtnGO.GetComponentInChildren<TextMeshProUGUI>();
                if (closeBtnTMP != null)
                {
                    closeBtnTMP.fontSize = 18f;
                    closeBtnTMP.fontStyle = FontStyles.Bold;
                    closeBtnTMP.color = ModernUITheme.TextSecondary;
                }
                closeBtnGO.GetComponent<Button>().onClick.AddListener(() => guideOverlayRoot.SetActive(false));

                // Subtitle
                GameObject subGO = CreateRuntimeText("Subtitle", "DaVinci Resolve-inspired kinematic trimmer and motion inspector for native .lsc clips.", cardGO.transform, 12, ModernUITheme.TextSecondary, font);
                subGO.GetComponent<LayoutElement>().minHeight = 20f;

                // Content / Tips Body
                string guideTips =
                    "<b>1. Media Pool & File Handoff</b>\n" +
                    "• Exclusively uses the native <b>.lsc</b> format (LeSoCo Motion Clip).\n" +
                    "• Demonstrations or trainee kicks recorded in coaching sessions are auto-imported when navigating to the Video Editor.\n\n" +
                    "<b>2. 3D Cinema Viewport & Camera Orbit</b>\n" +
                    "• <b>Left-Click Drag:</b> Orbit smoothly around athlete / Pelé\n" +
                    "• <b>Right-Click Drag:</b> Pan camera • <b>Scroll Wheel:</b> Zoom\n" +
                    "• Click 'RESET CAMERA' to re-center the 3D viewport instantly.\n\n" +
                    "<b>3. Frame-Accurate Scrubbing & Trimming</b>\n" +
                    "• <b>Space:</b> Play / Pause • <b>Left/Right Arrows:</b> Step single frames\n" +
                    "• Press <b>[I]</b> (or 'MARK IN') to set the start boundary.\n" +
                    "• Press <b>[O]</b> (or 'MARK OUT') to set the end boundary.\n" +
                    "• Toggle <b>LOOP</b> to endlessly repeat the trimmed segment.\n\n" +
                    "<b>4. Kinematic Speed & Export</b>\n" +
                    "• Select <b>0.25x / 0.5x / 1x / 2x</b> for slow-motion posture analysis.\n" +
                    "• Edit Clip Title, Athlete Name, and Coach Notes in the Inspector, then click <b>'EXPORT .LSC'</b>.\n" +
                    "• Click <b>'◀ COACH'</b> to return seamlessly to your coaching session or tutorial.";

                GameObject bodyGO = CreateRuntimeText("Guide_Text", guideTips, cardGO.transform, 12, ModernUITheme.TextPrimary, font);
                bodyGO.GetComponent<LayoutElement>().minHeight = 310f;
                var bTMP = bodyGO.GetComponent<TextMeshProUGUI>();
                bTMP.lineSpacing = 6f;

                // Bottom Done Button
                GameObject doneBtnGO = CreateRuntimeButton("Btn_DoneGuide", "GOT IT • CLOSE GUIDE", cardGO.transform, new Vector2(200, 36), ModernUITheme.BtnSnapshot, font);
                doneBtnGO.GetComponent<LayoutElement>().preferredHeight = 38f;
                doneBtnGO.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
                ModernUITheme.ApplyButtonOutline(doneBtnGO, new Color(0.39f, 0.28f, 0.75f, 0.6f));
                doneBtnGO.GetComponent<Button>().onClick.AddListener(() => guideOverlayRoot.SetActive(false));
            }
        }

        #endregion

        #region Timeline Thumbnails & Hover Preview

        /// <summary>
        /// Asynchronously generates a filmstrip of sampled thumbnails across the duration of the loaded motion clip.
        /// Samples the 3D character pose at discrete intervals, renders snapshots, and populates the timeline track.
        /// </summary>
        public void GenerateTimelineThumbnails()
        {
            if (!HasClipLoaded || runtimeFrames == null || runtimeFrames.Count == 0) return;

            if (thumbnailGenCoroutine != null)
            {
                StopCoroutine(thumbnailGenCoroutine);
                thumbnailGenCoroutine = null;
            }

            // Clean up any previously generated textures
            for (int i = 0; i < generatedThumbnailTextures.Count; i++)
            {
                if (generatedThumbnailTextures[i] != null)
                {
                    Destroy(generatedThumbnailTextures[i]);
                }
            }
            generatedThumbnailTextures.Clear();

            thumbnailGenCoroutine = StartCoroutine(GenerateThumbnailsRoutine());
        }

        private IEnumerator GenerateThumbnailsRoutine()
        {
            EnsureFilmstripSlots();
            if (filmstripImages == null || filmstripImages.Count == 0) yield break;

            int originalFrame = currentFrame;

            if (avatarAnimator == null)
            {
                avatarAnimator = FindFirstObjectByType<Animator>();
            }
            UpdateAvatarVisibility();

            int thumbW = 384;
            int thumbH = 216;
            RenderTexture thumbRT = RenderTexture.GetTemporary(thumbW, thumbH, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);

            for (int i = 0; i < filmstripImages.Count; i++)
            {
                if (runtimeFrames == null || runtimeFrames.Count == 0) break;

                while (isUserScrubbing || isPlaying || isDraggingTrimIn || isDraggingTrimOut || isDraggingPlayhead)
                {
                    yield return null;
                }

                float t = (float)i / Mathf.Max(1, filmstripImages.Count - 1);
                int sampleFrame = Mathf.Clamp(Mathf.RoundToInt(t * (runtimeFrames.Count - 1)), 0, runtimeFrames.Count - 1);

                EvaluateFrame(sampleFrame);

                if (cinemaCamera != null)
                {
                    RenderTexture prevCamTarget = cinemaCamera.targetTexture;
                    cinemaCamera.targetTexture = thumbRT;
                    cinemaCamera.Render();
                    cinemaCamera.targetTexture = prevCamTarget;

                    RenderTexture prevActive = RenderTexture.active;
                    RenderTexture.active = thumbRT;
                    Texture2D thumbTex = new Texture2D(thumbW, thumbH, TextureFormat.RGB24, false);
                    thumbTex.name = $"Filmstrip_Thumb_{i}";
                    thumbTex.ReadPixels(new Rect(0, 0, thumbW, thumbH), 0, 0);
                    thumbTex.Apply();
                    RenderTexture.active = prevActive;

                    generatedThumbnailTextures.Add(thumbTex);
                    if (i < filmstripImages.Count && filmstripImages[i] != null)
                    {
                        filmstripImages[i].texture = thumbTex;
                        filmstripImages[i].color = Color.white;
                    }
                }
                else
                {
                    Texture2D fallbackTex = CreateProceduralThumb(i, filmstripImages.Count);
                    generatedThumbnailTextures.Add(fallbackTex);
                    if (i < filmstripImages.Count && filmstripImages[i] != null)
                    {
                        filmstripImages[i].texture = fallbackTex;
                        filmstripImages[i].color = Color.white;
                    }
                }

                yield return null;
            }

            RenderTexture.ReleaseTemporary(thumbRT);

            // Restore original frame pose and camera
            if (HasClipLoaded && runtimeFrames != null && originalFrame < runtimeFrames.Count)
            {
                EvaluateFrame(originalFrame);
                if (cinemaCamera != null) cinemaCamera.Render();
            }

            thumbnailGenCoroutine = null;
        }

        private Texture2D CreateProceduralThumb(int index, int total)
        {
            int w = 64;
            int h = 36;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.name = $"Procedural_Thumb_{index}";
            Color[] colors = new Color[w * h];
            float t = (float)index / Mathf.Max(1, total - 1);
            Color colA = new Color(0.10f, 0.14f, 0.20f);
            Color colB = Color.Lerp(new Color(0.15f, 0.38f, 0.58f), new Color(0.20f, 0.50f, 0.45f), t);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / w;
                    float wave = Mathf.Sin((nx + t) * Mathf.PI * 4f) * 0.15f;
                    Color c = Color.Lerp(colA, colB, Mathf.Clamp01(ny + wave));
                    colors[y * w + x] = c;
                }
            }
            tex.SetPixels(colors);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Clears all generated filmstrip thumbnails and resets slot graphics.
        /// </summary>
        public void ClearTimelineThumbnails()
        {
            if (thumbnailGenCoroutine != null)
            {
                StopCoroutine(thumbnailGenCoroutine);
                thumbnailGenCoroutine = null;
            }

            for (int i = 0; i < generatedThumbnailTextures.Count; i++)
            {
                if (generatedThumbnailTextures[i] != null)
                {
                    Destroy(generatedThumbnailTextures[i]);
                }
            }
            generatedThumbnailTextures.Clear();

            for (int i = 0; i < filmstripImages.Count; i++)
            {
                if (filmstripImages[i] != null)
                {
                    filmstripImages[i].texture = null;
                    filmstripImages[i].color = new Color(0.12f, 0.16f, 0.22f, 0.6f);
                }
            }
        }

        /// <summary>
        /// Ensures the Block_Track_V1 contains the filmstrip strip container and thumbnail slots.
        /// </summary>
        public void EnsureFilmstripSlots(Transform blockV1T = null)
        {
            if (blockV1T == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
                if (canvas != null)
                {
                    blockV1T = FindDeepChild(canvas.transform, "Block_Track_V1");
                }
            }

            if (blockV1T == null) return;

            if (blockV1T.GetComponent<RectMask2D>() == null)
            {
                blockV1T.gameObject.AddComponent<RectMask2D>();
            }

            Transform stripT = blockV1T.Find("Filmstrip_Strip");
            GameObject stripGO;
            if (stripT == null)
            {
                stripGO = new GameObject("Filmstrip_Strip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                stripGO.transform.SetParent(blockV1T, false);
                stripGO.transform.SetAsFirstSibling();
                RectTransform sr = stripGO.GetComponent<RectTransform>();
                sr.anchorMin = Vector2.zero;
                sr.anchorMax = Vector2.one;
                sr.offsetMin = Vector2.zero;
                sr.offsetMax = Vector2.zero;

                var hlg = stripGO.GetComponent<HorizontalLayoutGroup>();
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = true;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.spacing = 1.5f;
            }
            else
            {
                stripGO = stripT.gameObject;
            }

            filmstripImages.Clear();
            for (int i = 0; i < THUMBNAIL_COUNT; i++)
            {
                string thumbName = $"Thumb_{i}";
                Transform tChild = stripGO.transform.Find(thumbName);
                GameObject tGO;
                if (tChild == null)
                {
                    tGO = new GameObject(thumbName, typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
                    tGO.transform.SetParent(stripGO.transform, false);
                    LayoutElement le = tGO.GetComponent<LayoutElement>();
                    le.flexibleWidth = 1f;
                    le.flexibleHeight = 1f;
                }
                else
                {
                    tGO = tChild.gameObject;
                }

                RawImage rImg = tGO.GetComponent<RawImage>();
                rImg.color = new Color(0.12f, 0.16f, 0.22f, 0.6f);
                filmstripImages.Add(rImg);
            }

            Transform badgeT = blockV1T.Find("Badge_Title");
            if (badgeT == null)
            {
                Transform oldTitle = blockV1T.Find("Text_V1ClipTitle");
                GameObject badgeGO = new GameObject("Badge_Title", typeof(RectTransform), typeof(Image));
                badgeGO.transform.SetParent(blockV1T, false);
                badgeGO.transform.SetAsLastSibling();
                RectTransform badgeRect = badgeGO.GetComponent<RectTransform>();
                badgeRect.anchorMin = new Vector2(0f, 0.5f);
                badgeRect.anchorMax = new Vector2(0f, 0.5f);
                badgeRect.pivot = new Vector2(0f, 0.5f);
                badgeRect.anchoredPosition = new Vector2(8, 0);
                badgeRect.sizeDelta = new Vector2(180, 24);
                badgeGO.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.12f, 0.82f);
                ModernUITheme.ApplyCardOutline(badgeGO, new Color(0.25f, 0.35f, 0.50f, 0.50f));

                if (oldTitle != null)
                {
                    oldTitle.SetParent(badgeGO.transform, false);
                    RectTransform tr = oldTitle.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero;
                    tr.anchorMax = Vector2.one;
                    tr.offsetMin = new Vector2(8, 0);
                    tr.offsetMax = new Vector2(-8, 0);
                    var tmp = oldTitle.GetComponent<TextMeshProUGUI>();
                    if (tmp != null) tmp.alignment = TextAlignmentOptions.MidlineLeft;
                }
            }
            else
            {
                badgeT.SetAsLastSibling();
            }
        }

        /// <summary>
        /// Ensures the floating DaVinci Resolve-style hover preview card exists.
        /// </summary>
        public void EnsureHoverPreviewCard(Transform rootTransform = null)
        {
            if (hoverPreviewCard != null) return;

            if (rootTransform == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
                if (canvas != null) rootTransform = canvas.transform;
            }

            if (rootTransform == null) return;

            Transform existingCard = FindDeepChild(rootTransform, "Timeline_HoverPreview");
            if (existingCard != null)
            {
                hoverPreviewCard = existingCard.gameObject;
                RectTransform ecr = existingCard.GetComponent<RectTransform>();
                if (ecr != null)
                {
                    ecr.anchorMin = new Vector2(0.5f, 0.5f);
                    ecr.anchorMax = new Vector2(0.5f, 0.5f);
                    ecr.pivot = new Vector2(0.5f, 0f);
                }
                hoverPreviewImage = FindChildComponent<RawImage>(hoverPreviewCard.transform, "Hover_Thumb");
                hoverPreviewText = FindChildComponent<TextMeshProUGUI>(hoverPreviewCard.transform, "Text_HoverInfo");
                return;
            }

            Transform parentTarget = timelineTrackRect != null ? timelineTrackRect.parent : rootTransform;
            if (parentTarget == null) parentTarget = rootTransform;

            TMP_FontAsset font = null;
            if (v1ClipTitleText != null) font = v1ClipTitleText.font;

            GameObject cardGO = new GameObject("Timeline_HoverPreview", typeof(RectTransform), typeof(Image));
            cardGO.transform.SetParent(parentTarget, false);
            cardGO.transform.SetAsLastSibling();

            RectTransform cr = cardGO.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.5f, 0.5f);
            cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.pivot = new Vector2(0.5f, 0f);
            cr.sizeDelta = new Vector2(160, 110);
            cardGO.GetComponent<Image>().color = new Color(0.09f, 0.10f, 0.13f, 0.95f);
            ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

            GameObject thumbGO = new GameObject("Hover_Thumb", typeof(RectTransform), typeof(RawImage));
            thumbGO.transform.SetParent(cardGO.transform, false);
            RectTransform tr = thumbGO.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0, 0);
            tr.anchorMax = new Vector2(1, 1);
            tr.offsetMin = new Vector2(6, 26);
            tr.offsetMax = new Vector2(-6, -6);
            hoverPreviewImage = thumbGO.GetComponent<RawImage>();
            hoverPreviewImage.color = Color.white;

            GameObject textGO = CreateRuntimeText("Text_HoverInfo", "00:00.00 (0f)", cardGO.transform, 10, ModernUITheme.TextAccentCyan, font);
            RectTransform txtRect = textGO.GetComponent<RectTransform>();
            txtRect.anchorMin = new Vector2(0, 0);
            txtRect.anchorMax = new Vector2(1, 0);
            txtRect.pivot = new Vector2(0.5f, 0);
            txtRect.anchoredPosition = new Vector2(0, 4);
            txtRect.sizeDelta = new Vector2(0, 20);
            hoverPreviewText = textGO.GetComponent<TextMeshProUGUI>();
            hoverPreviewText.alignment = TextAlignmentOptions.Center;
            hoverPreviewText.fontStyle = FontStyles.Bold;

            hoverPreviewCard = cardGO;
            hoverPreviewCard.SetActive(false);
        }

        /// <summary>
        /// Updates the hover preview card position and frame content based on pointer position.
        /// </summary>
        public void UpdateHoverPreview(UnityEngine.EventSystems.PointerEventData ped)
        {
            if (!HasClipLoaded || timelineTrackRect == null || hoverPreviewCard == null || TotalFrames <= 0) return;

            RectTransform lanesRT = timelineTrackRect.parent as RectTransform;
            if (lanesRT == null) lanesRT = timelineTrackRect;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(lanesRT, ped.position, ped.pressEventCamera, out Vector2 localInLanes))
                return;

            if (hoverPreviewCard.transform.parent != lanesRT)
            {
                hoverPreviewCard.transform.SetParent(lanesRT, false);
            }
            hoverPreviewCard.transform.SetAsLastSibling();

            RectTransform cardRT = hoverPreviewCard.GetComponent<RectTransform>();
            cardRT.anchorMin = new Vector2(0.5f, 0.5f);
            cardRT.anchorMax = new Vector2(0.5f, 0.5f);
            cardRT.pivot = new Vector2(0.5f, 0f);

            float normT = Mathf.Clamp01((localInLanes.x - lanesRT.rect.xMin) / Mathf.Max(1f, lanesRT.rect.width));
            int previewFrame = Mathf.Clamp(Mathf.RoundToInt(normT * (TotalFrames - 1)), 0, Mathf.Max(0, TotalFrames - 1));

            float cardW = cardRT.rect.width > 0 ? cardRT.rect.width : 160f;
            float minX = lanesRT.rect.xMin + cardW * 0.5f + 4f;
            float maxX = lanesRT.rect.xMax - cardW * 0.5f - 4f;
            float clampedX = Mathf.Clamp(localInLanes.x, minX, maxX);
            float targetY = lanesRT.rect.yMax + 6f;

            cardRT.anchoredPosition = new Vector2(clampedX, targetY);

            if (hoverPreviewText != null)
            {
                hoverPreviewText.text = $"{FormatTime(previewFrame)} <color=#888>({previewFrame}f)</color>";
            }

            if (hoverPreviewImage != null)
            {
                if (isUserScrubbing && cinemaRenderTexture != null)
                {
                    hoverPreviewImage.texture = cinemaRenderTexture;
                }
                else if (generatedThumbnailTextures != null && generatedThumbnailTextures.Count > 0)
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(normT * (generatedThumbnailTextures.Count - 1)), 0, generatedThumbnailTextures.Count - 1);
                    hoverPreviewImage.texture = generatedThumbnailTextures[idx];
                }
                else if (cinemaRenderTexture != null)
                {
                    hoverPreviewImage.texture = cinemaRenderTexture;
                }
            }

            if (!hoverPreviewCard.activeSelf) hoverPreviewCard.SetActive(true);
        }

        /// <summary>
        /// Updates the hover preview card to track the current scrub playhead position.
        /// </summary>
        public void UpdateHoverPreviewFromCurrentFrame()
        {
            if (timelineTrackRect == null || hoverPreviewCard == null || TotalFrames <= 0) return;

            RectTransform lanesRT = timelineTrackRect.parent as RectTransform;
            if (lanesRT == null) lanesRT = timelineTrackRect;

            if (hoverPreviewCard.transform.parent != lanesRT)
            {
                hoverPreviewCard.transform.SetParent(lanesRT, false);
            }
            hoverPreviewCard.transform.SetAsLastSibling();

            RectTransform cardRT = hoverPreviewCard.GetComponent<RectTransform>();
            cardRT.anchorMin = new Vector2(0.5f, 0.5f);
            cardRT.anchorMax = new Vector2(0.5f, 0.5f);
            cardRT.pivot = new Vector2(0.5f, 0f);

            float normT = (TotalFrames > 1) ? Mathf.Clamp01((float)currentFrame / (TotalFrames - 1)) : 0f;
            float posX = Mathf.Lerp(lanesRT.rect.xMin, lanesRT.rect.xMax, normT);

            float cardW = cardRT.rect.width > 0 ? cardRT.rect.width : 160f;
            float minX = lanesRT.rect.xMin + cardW * 0.5f + 4f;
            float maxX = lanesRT.rect.xMax - cardW * 0.5f - 4f;
            float clampedX = Mathf.Clamp(posX, minX, maxX);
            float targetY = lanesRT.rect.yMax + 6f;

            cardRT.anchoredPosition = new Vector2(clampedX, targetY);

            if (hoverPreviewText != null)
            {
                hoverPreviewText.text = $"{FormatTime(currentFrame)} <color=#888>({currentFrame}f)</color>";
            }

            if (hoverPreviewImage != null)
            {
                if (cinemaRenderTexture != null)
                {
                    hoverPreviewImage.texture = cinemaRenderTexture;
                }
                else if (generatedThumbnailTextures != null && generatedThumbnailTextures.Count > 0)
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(normT * (generatedThumbnailTextures.Count - 1)), 0, generatedThumbnailTextures.Count - 1);
                    hoverPreviewImage.texture = generatedThumbnailTextures[idx];
                }
            }

            if (!hoverPreviewCard.activeSelf) hoverPreviewCard.SetActive(true);
        }

        /// <summary>
        /// Hides the hover preview card when the pointer exits the timeline area and not actively scrubbing or trimming.
        /// </summary>
        public void HideHoverPreview()
        {
            if (hoverPreviewCard != null && !isUserScrubbing && !isDraggingTrimIn && !isDraggingTrimOut && !isDraggingPlayhead)
            {
                hoverPreviewCard.SetActive(false);
            }
        }

        #endregion

        #region Runtime UI Auto-Builder

        private void EnsureUIBuilt()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGO.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            ModernUITheme.ConfigureCanvasFor4K(canvas, 1.0f);

            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            }

            if (monitorDisplay == null || timelineSlider == null || saveTrimmedLscButton == null)
            {
                if (canvas.transform.Find("Top_Navbar") == null && canvas.transform.Find("Lower_TimelineDeck") == null && canvas.transform.Find("ControlPanel") == null)
                {
                    BuildRuntimeUIHierarchy(canvas.transform);
                }
            }

            ModernUITheme.UpgradeHierarchyToVectorFidelity(canvas.transform);
        }

        private void BuildRuntimeUIHierarchy(Transform canvasT)
        {
            TMP_FontAsset defaultFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            // --- 0. Matte Obsidian Backdrop ---
            GameObject bgGO = new GameObject("Background_Matte", typeof(RectTransform), typeof(Image));
            bgGO.transform.SetParent(canvasT, false);
            RectTransform bgRect = bgGO.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero; bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            bgGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;

            // --- 1. Top Header Navbar (DaVinci Resolve Style) ---
            BuildRuntimeTopNavbar(canvasT, defaultFont);

            // --- 2. Upper Workspace Deck: Media Pool | Cinema Monitor | Inspector ---
            BuildRuntimeUpperWorkspace(canvasT, defaultFont);

            // --- 3. Lower Workspace Deck: DaVinci Multi-Track Timeline & Fairlight Mixer ---
            BuildRuntimeTimelineDeck(canvasT, defaultFont);

            // --- 4. Return / Transition Loading Screen ---
            BuildRuntimeLoadingScreen(canvasT, defaultFont);

            // --- 5. Apply Crisp Vector / PNG Icons Across All Editor Controls ---
            ApplyEditorIcons(canvasT);
        }

        private void BuildRuntimeTopNavbar(Transform canvasT, TMP_FontAsset font)
        {
            GameObject navGO = new GameObject("Top_Navbar", typeof(RectTransform), typeof(Image));
            navGO.transform.SetParent(canvasT, false);
            RectTransform navRect = navGO.GetComponent<RectTransform>();
            navRect.anchorMin = new Vector2(0, 1); navRect.anchorMax = new Vector2(1, 1);
            navRect.pivot = new Vector2(0.5f, 1);
            navRect.anchoredPosition = Vector2.zero;
            navRect.sizeDelta = new Vector2(0, 44);
            navGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(navGO, ModernUITheme.ResolveBorder);

            // Coach Return Button
            GameObject backBtnGO = CreateRuntimeButton("Btn_BackToMain", "◀ COACH", navGO.transform, new Vector2(95, 30), ModernUITheme.ResolveCardBg, font);
            RectTransform backRect = backBtnGO.GetComponent<RectTransform>();
            backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0, 0.5f);
            backRect.anchoredPosition = new Vector2(12, 0);
            backToMainSceneButton = backBtnGO.GetComponent<Button>();
            backToMainSceneButton.onClick.RemoveAllListeners();
            backToMainSceneButton.onClick.AddListener(ReturnToMainScene);

            // Center Clip Title Display (Replaced "LESOCO RESOLVE" with Active Clip Title)
            GameObject centerGO = new GameObject("Center_ProjectDisplay", typeof(RectTransform), typeof(Image));
            centerGO.transform.SetParent(navGO.transform, false);
            RectTransform cRect = centerGO.GetComponent<RectTransform>();
            cRect.anchorMin = cRect.anchorMax = cRect.pivot = new Vector2(0.5f, 0.5f);
            cRect.anchoredPosition = Vector2.zero;
            cRect.sizeDelta = new Vector2(460, 28);
            centerGO.GetComponent<Image>().color = Color.clear;

            GameObject fileNameTextGO = CreateRuntimeText("Text_FileName", "No .lsc clip loaded", centerGO.transform, 12, ModernUITheme.TextPrimary, font);
            RectTransform fnRect = fileNameTextGO.GetComponent<RectTransform>();
            fnRect.anchorMin = Vector2.zero; fnRect.anchorMax = Vector2.one;
            fnRect.offsetMin = new Vector2(10, 0); fnRect.offsetMax = new Vector2(-10, 0);
            var titleTMP = fileNameTextGO.GetComponent<TextMeshProUGUI>();
            titleTMP.alignment = TextAlignmentOptions.Center;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.overflowMode = TextOverflowModes.Ellipsis;
            clipTitleBadgeText = titleTMP;

            // Right Action Controls
            GameObject rightGO = new GameObject("Right_Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rightGO.transform.SetParent(navGO.transform, false);
            RectTransform rRect = rightGO.GetComponent<RectTransform>();
            rRect.anchorMin = rRect.anchorMax = rRect.pivot = new Vector2(1, 0.5f);
            rRect.anchoredPosition = new Vector2(-12, 0);
            rRect.sizeDelta = new Vector2(85, 36);
            var rhlg = rightGO.GetComponent<HorizontalLayoutGroup>();
            rhlg.childControlWidth = false; rhlg.childControlHeight = true;
            rhlg.childForceExpandWidth = false; rhlg.childForceExpandHeight = true;
            rhlg.childAlignment = TextAnchor.MiddleRight;
            rhlg.spacing = 10;

            // Guide Button
            GameObject guideBtnGO = CreateRuntimeButton("Btn_Guide", "? GUIDE", rightGO.transform, new Vector2(75, 30), ModernUITheme.ResolveCardBg, font);
            ModernUITheme.ApplyButtonOutline(guideBtnGO, new Color(0.18f, 0.48f, 0.95f, 0.6f));
            guideButton = guideBtnGO.GetComponent<Button>();
            guideButton.onClick.RemoveAllListeners();
            guideButton.onClick.AddListener(ToggleGuideOverlay);
        }

        private void BuildRuntimeUpperWorkspace(Transform canvasT, TMP_FontAsset font)
        {
            GameObject upperDeckGO = new GameObject("Upper_WorkspaceDeck", typeof(RectTransform));
            upperDeckGO.transform.SetParent(canvasT, false);
            RectTransform udRect = upperDeckGO.GetComponent<RectTransform>();
            udRect.anchorMin = new Vector2(0.005f, 0.132f);
            udRect.anchorMax = new Vector2(0.995f, 0.952f);
            udRect.offsetMin = udRect.offsetMax = Vector2.zero;

            // Left: Media Pool Bin (22% width)
            BuildRuntimeMediaPoolColumn(upperDeckGO.transform, font);

            // Center: Cinema Monitor Viewport + Transport (54% width)
            BuildRuntimeMonitorColumn(upperDeckGO.transform, font);

            // Right: Inspector Properties Panel (22% width)
            BuildRuntimeInspectorColumn(upperDeckGO.transform, font);
        }

        private void BuildRuntimeMediaPoolColumn(Transform parent, TMP_FontAsset font)
        {
            GameObject poolGO = new GameObject("Column_MediaPool", typeof(RectTransform), typeof(Image));
            poolGO.transform.SetParent(parent, false);
            RectTransform pRect = poolGO.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0, 0); pRect.anchorMax = new Vector2(0.220f, 1);
            pRect.offsetMin = pRect.offsetMax = Vector2.zero;
            poolGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(poolGO, ModernUITheme.ResolveBorder);

            // Header Strip
            GameObject headerGO = new GameObject("Header_MediaPool", typeof(RectTransform), typeof(Image));
            headerGO.transform.SetParent(poolGO.transform, false);
            RectTransform hRect = headerGO.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0, 1); hRect.anchorMax = new Vector2(1, 1);
            hRect.pivot = new Vector2(0.5f, 1); hRect.anchoredPosition = Vector2.zero;
            hRect.sizeDelta = new Vector2(0, 32);
            headerGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(headerGO, ModernUITheme.ResolveBorder);

            ConfigureMediaPoolHeader(headerGO.transform, font);

            // Media Pool Content Stack
            GameObject contentGO = new GameObject("Pool_Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGO.transform.SetParent(poolGO.transform, false);
            RectTransform cRect = contentGO.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero; cRect.anchorMax = Vector2.one;
            cRect.offsetMin = new Vector2(10, 90); cRect.offsetMax = new Vector2(-10, -42);
            var vlg = contentGO.GetComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.spacing = 10;

            // Active Clip Card
            GameObject activeCard = new GameObject("Card_ActiveClip", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(Button));
            activeCard.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(activeCard).preferredHeight = 84;
            activeCard.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(activeCard, ModernUITheme.ResolveBlueTrack);
            var cardBtn = activeCard.GetComponent<Button>();
            cardBtn.targetGraphic = activeCard.GetComponent<Image>();
            cardBtn.onClick.AddListener(() =>
            {
                if (currentClip == null || currentClip.frames == null || currentClip.frames.Count == 0)
                    ImportFromPreviousScreen();
                else
                    SeekToFrame(0);
            });

            GameObject iconThumb = new GameObject("Icon_Thumb", typeof(RectTransform), typeof(Image));
            iconThumb.transform.SetParent(activeCard.transform, false);
            RectTransform itRect = iconThumb.GetComponent<RectTransform>();
            itRect.anchorMin = new Vector2(0, 0.5f); itRect.anchorMax = new Vector2(0, 0.5f);
            itRect.pivot = new Vector2(0, 0.5f); itRect.anchoredPosition = new Vector2(10, 0);
            itRect.sizeDelta = new Vector2(48, 48);
            iconThumb.GetComponent<Image>().color = ModernUITheme.ResolveBlueTrack;
            CreateRuntimeText("Icon_Label", "🎬", iconThumb.transform, 22, Color.white, font).GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;

            GameObject poolTitle = CreateRuntimeText("Text_PoolClipTitle", "No clip loaded", activeCard.transform, 13, ModernUITheme.TextPrimary, font);
            RectTransform ptRect = poolTitle.GetComponent<RectTransform>();
            ptRect.anchoredPosition = new Vector2(68, 14);
            poolTitle.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            mediaPoolClipTitleText = poolTitle.GetComponent<TextMeshProUGUI>();

            GameObject poolInfo = CreateRuntimeText("Text_PoolClipInfo", "0 frames • 0.00s • 60 FPS", activeCard.transform, 11, ModernUITheme.TextSecondary, font);
            poolInfo.GetComponent<RectTransform>().anchoredPosition = new Vector2(68, -8);
            mediaPoolClipInfoText = poolInfo.GetComponent<TextMeshProUGUI>();

            GameObject formatBadge = CreateRuntimeText("Tag_Format", "NATIVE .LSC", activeCard.transform, 10, ModernUITheme.TextAccentCyan, font);
            formatBadge.GetComponent<RectTransform>().anchoredPosition = new Vector2(68, -26);

            // Import Motion from Previous Screen / Coach Session
            GameObject importSessionBtn = CreateRuntimeButton("Btn_ImportSessionMotion", "◀ IMPORT COACH MOTION", contentGO.transform, new Vector2(0, 36), ModernUITheme.ResolveBlueTrack, font);
            GetOrAddLayoutElement(importSessionBtn).preferredHeight = 36;
            ModernUITheme.ApplyButtonOutline(importSessionBtn, ModernUITheme.TextAccentCyan);
            importSessionMotionButton = importSessionBtn.GetComponent<Button>();
            importSessionMotionButton.onClick.RemoveAllListeners();
            importSessionMotionButton.onClick.AddListener(() => ImportFromPreviousScreen());

            // Start New Session (Reset Motion) Button
            GameObject resetSessionBtn = CreateRuntimeButton("Btn_ResetSession_Pool", "↺ START NEW SESSION", contentGO.transform, new Vector2(0, 36), ModernUITheme.ResolveCardBg, font);
            GetOrAddLayoutElement(resetSessionBtn).preferredHeight = 36;
            resetSessionBtn.GetComponent<Button>().onClick.AddListener(StartNewSession);
            newSessionButton = resetSessionBtn.GetComponent<Button>();

            // Browse / Open .LSC Motion File Button
            GameObject importBtn = CreateRuntimeButton("Btn_OpenClip_Pool", "＋ BROWSE .LSC FILE...", contentGO.transform, new Vector2(0, 36), ModernUITheme.ResolveCardBg, font);
            GetOrAddLayoutElement(importBtn).preferredHeight = 36;
            openLscFileButton = importBtn.GetComponent<Button>();
            openLscFileButton.onClick.RemoveAllListeners();
            openLscFileButton.onClick.AddListener(PromptOpenLscClip);

            // Pinned Bottom Specs Card
            GameObject specsCard = new GameObject("Card_BinSpecs", typeof(RectTransform), typeof(Image));
            specsCard.transform.SetParent(poolGO.transform, false);
            RectTransform scRect = specsCard.GetComponent<RectTransform>();
            scRect.anchorMin = new Vector2(0, 0); scRect.anchorMax = new Vector2(1, 0);
            scRect.pivot = new Vector2(0.5f, 0); scRect.anchoredPosition = new Vector2(0, 10);
            scRect.sizeDelta = new Vector2(-20, 72);
            specsCard.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(specsCard, ModernUITheme.ResolveBorder);

            GameObject s1 = CreateRuntimeText("S1", "Format: LeSoCo Kinematics (.lsc)", specsCard.transform, 11, ModernUITheme.TextSecondary, font);
            s1.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 18);
            GameObject s2 = CreateRuntimeText("S2", "Sensor Rig: 12 IMUs • 60 / 120 FPS", specsCard.transform, 11, ModernUITheme.TextSecondary, font);
            s2.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, -2);
            GameObject s3 = CreateRuntimeText("S3", "Rig: Unity Humanoid Compatible", specsCard.transform, 11, ModernUITheme.TextMuted, font);
            s3.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, -22);
        }

        private void BuildRuntimeMonitorColumn(Transform parent, TMP_FontAsset font)
        {
            GameObject monitorColGO = new GameObject("Column_CinemaMonitor", typeof(RectTransform), typeof(Image));
            monitorColGO.transform.SetParent(parent, false);
            RectTransform mcRect = monitorColGO.GetComponent<RectTransform>();
            mcRect.anchorMin = new Vector2(0.226f, 0); mcRect.anchorMax = new Vector2(0.774f, 1);
            mcRect.offsetMin = mcRect.offsetMax = Vector2.zero;
            monitorColGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(monitorColGO, ModernUITheme.ResolveBorder);

            // 1. Cinema Viewport (Upper part)
            GameObject monitorGO = new GameObject("VideoMonitor", typeof(RectTransform), typeof(Image));
            monitorGO.transform.SetParent(monitorColGO.transform, false);
            RectTransform mRect = monitorGO.GetComponent<RectTransform>();
            mRect.anchorMin = new Vector2(0, 0); mRect.anchorMax = new Vector2(1, 1);
            mRect.offsetMin = new Vector2(0, 56); mRect.offsetMax = Vector2.zero;
            monitorGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(monitorGO, ModernUITheme.ResolveBorder);

            GameObject vpGO = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            vpGO.transform.SetParent(monitorGO.transform, false);
            RectTransform vpRect = vpGO.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero; vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(8, 8); vpRect.offsetMax = new Vector2(-8, -8);
            vpGO.GetComponent<Image>().color = Color.black;
            vpGO.GetComponent<Mask>().showMaskGraphic = false;

            GameObject rawGO = new GameObject("Video_RawImage", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            rawGO.transform.SetParent(vpGO.transform, false);
            RectTransform rRect = rawGO.GetComponent<RectTransform>();
            rRect.anchorMin = rRect.anchorMax = rRect.pivot = new Vector2(0.5f, 0.5f);
            rRect.sizeDelta = new Vector2(1280, 720);

            RawImage rawImg = rawGO.GetComponent<RawImage>();
            rawImg.color = new Color(0.10f, 0.11f, 0.14f, 1f);
            AspectRatioFitter arf = rawGO.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 16f / 9f;
            monitorDisplay = rawImg;
            aspectFitter = arf;

            // Watermark timecode overlay
            GameObject overlayGO = CreateRuntimeText("Text_MonitorOverlay", "● 0.00s", vpGO.transform, 13, new Color(1f, 1f, 1f, 0.7f), font);
            RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
            ovRect.anchorMin = new Vector2(1, 1); ovRect.anchorMax = new Vector2(1, 1);
            ovRect.pivot = new Vector2(1, 1); ovRect.anchoredPosition = new Vector2(-14, -12);
            var ovTMP = overlayGO.GetComponent<TextMeshProUGUI>();
            ovTMP.fontStyle = FontStyles.Bold;
            monitorOverlayText = ovTMP;

            // Viewport Camera Controls Bar (Top Left)
            GameObject vpBarGO = new GameObject("Bar_ViewportControls", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            vpBarGO.transform.SetParent(vpGO.transform, false);
            RectTransform vbRect = vpBarGO.GetComponent<RectTransform>();
            vbRect.anchorMin = new Vector2(0, 1); vbRect.anchorMax = new Vector2(0, 1);
            vbRect.pivot = new Vector2(0, 1);
            vbRect.anchoredPosition = new Vector2(10, -10);
            vbRect.sizeDelta = new Vector2(120, 26);
            var vbhlg = vpBarGO.GetComponent<HorizontalLayoutGroup>();
            vbhlg.childControlWidth = false; vbhlg.childControlHeight = true;
            vbhlg.spacing = 6;

            GameObject btnReset = CreateRuntimeButton("Btn_ResetCamera", "⟳ RESET VIEW", vpBarGO.transform, new Vector2(105, 24), ModernUITheme.ResolveCardBg, font);
            resetCameraButton = btnReset.GetComponent<Button>();
            resetCameraButton.onClick.AddListener(ResetCinemaCamera);

            // Placeholder Prompt
            GameObject promptGO = new GameObject("Placeholder_Prompt", typeof(RectTransform));
            promptGO.transform.SetParent(vpGO.transform, false);
            RectTransform prRect = promptGO.GetComponent<RectTransform>();
            prRect.anchorMin = new Vector2(0.15f, 0.25f); prRect.anchorMax = new Vector2(0.85f, 0.75f);
            prRect.offsetMin = prRect.offsetMax = Vector2.zero;

            GameObject pTextGO = CreateRuntimeText("Prompt_Text", "No .LSC Motion Clip Loaded\n\nClick 'OPEN .LSC' or '+ IMPORT .LSC MOTION FILE' to load recorded kinematics.\n\n(Exclusively supports LeSoCo .lsc format)", promptGO.transform, 16, ModernUITheme.TextSecondary, font);
            RectTransform ptRect = pTextGO.GetComponent<RectTransform>();
            ptRect.anchorMin = Vector2.zero; ptRect.anchorMax = Vector2.one;
            ptRect.offsetMin = ptRect.offsetMax = Vector2.zero;
            pTextGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
            placeholderPrompt = promptGO;

            // 2. DaVinci Resolve Cinema Transport Strip (Bottom part, height 52px)
            GameObject transportGO = new GameObject("Transport_Bar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            transportGO.transform.SetParent(monitorColGO.transform, false);
            RectTransform tRect = transportGO.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0, 0); tRect.anchorMax = new Vector2(1, 0);
            tRect.pivot = new Vector2(0.5f, 0);
            tRect.sizeDelta = new Vector2(0, 52);
            tRect.anchoredPosition = Vector2.zero;
            transportGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(transportGO, ModernUITheme.ResolveBorder);

            var thlg = transportGO.GetComponent<HorizontalLayoutGroup>();
            thlg.childControlWidth = false; thlg.childControlHeight = true;
            thlg.childForceExpandWidth = false; thlg.childForceExpandHeight = true;
            thlg.childAlignment = TextAnchor.MiddleCenter;
            thlg.spacing = 8;

            jumpInButton = CreateRuntimeButton("Btn_JumpIn", "|◀", transportGO.transform, new Vector2(42, 34), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();
            stepBackButton = CreateRuntimeButton("Btn_StepBack", "◀ 1f", transportGO.transform, new Vector2(50, 34), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();

            GameObject playBtn = CreateRuntimeButton("Btn_PlayPause", "▶ PLAY", transportGO.transform, new Vector2(95, 34), ModernUITheme.BtnPlay, font);
            playBtn.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            playPauseButton = playBtn.GetComponent<Button>();
            playPauseButtonText = playBtn.GetComponentInChildren<TextMeshProUGUI>();

            stepForwardButton = CreateRuntimeButton("Btn_StepForward", "1f ▶", transportGO.transform, new Vector2(50, 34), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();
            jumpOutButton = CreateRuntimeButton("Btn_JumpOut", "▶|", transportGO.transform, new Vector2(42, 34), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();

            // Loop Toggle
            GameObject toggleGO = new GameObject("Toggle_LoopTrim", typeof(RectTransform), typeof(UnityEngine.UI.Toggle), typeof(HorizontalLayoutGroup));
            toggleGO.transform.SetParent(transportGO.transform, false);
            toggleGO.GetComponent<RectTransform>().sizeDelta = new Vector2(90, 34);
            var toghlg = toggleGO.GetComponent<HorizontalLayoutGroup>();
            toghlg.childControlWidth = false; toghlg.childControlHeight = false;
            toghlg.spacing = 6; toghlg.childAlignment = TextAnchor.MiddleCenter;

            GameObject checkGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
            checkGO.transform.SetParent(toggleGO.transform, false);
            checkGO.GetComponent<RectTransform>().sizeDelta = new Vector2(18, 18);
            checkGO.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(checkGO, ModernUITheme.ResolveBorder);

            GameObject checkmarkGO = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            checkmarkGO.transform.SetParent(checkGO.transform, false);
            checkmarkGO.GetComponent<RectTransform>().sizeDelta = new Vector2(12, 12);
            checkmarkGO.GetComponent<Image>().color = ModernUITheme.TextAccentMint;

            GameObject loopLabel = CreateRuntimeText("Label", "🔁 Loop", toggleGO.transform, 11, ModernUITheme.TextSecondary, font);
            loopLabel.GetComponent<RectTransform>().sizeDelta = new Vector2(55, 20);

            var toggle = toggleGO.GetComponent<UnityEngine.UI.Toggle>();
            toggle.targetGraphic = checkGO.GetComponent<Image>();
            toggle.graphic = checkmarkGO.GetComponent<Image>();
            toggle.isOn = true;
            loopTrimToggle = toggle;

            CreateRuntimeSeparator(transportGO.transform);

            // Speed Chips
            speedQuarterBtn = CreateRuntimeButton("Btn_025x", "0.25x", transportGO.transform, new Vector2(44, 30), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();
            speedHalfBtn = CreateRuntimeButton("Btn_05x", "0.5x", transportGO.transform, new Vector2(40, 30), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();
            speedNormalBtn = CreateRuntimeButton("Btn_1x", "1.0x", transportGO.transform, new Vector2(40, 30), ModernUITheme.BtnPlay, font).GetComponent<Button>();
            speedDoubleBtn = CreateRuntimeButton("Btn_2x", "2.0x", transportGO.transform, new Vector2(40, 30), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();
        }

        private void BuildRuntimeInspectorColumn(Transform parent, TMP_FontAsset font)
        {
            GameObject inspColGO = new GameObject("Column_Inspector", typeof(RectTransform), typeof(Image));
            inspColGO.transform.SetParent(parent, false);
            RectTransform icRect = inspColGO.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0.780f, 0); icRect.anchorMax = new Vector2(1f, 1);
            icRect.offsetMin = icRect.offsetMax = Vector2.zero;
            inspColGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(inspColGO, ModernUITheme.ResolveBorder);

            // Header Strip
            GameObject headerGO = new GameObject("Header_Inspector", typeof(RectTransform), typeof(Image));
            headerGO.transform.SetParent(inspColGO.transform, false);
            RectTransform hRect = headerGO.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0, 1); hRect.anchorMax = new Vector2(1, 1);
            hRect.pivot = new Vector2(0.5f, 1); hRect.anchoredPosition = Vector2.zero;
            hRect.sizeDelta = new Vector2(0, 32);
            headerGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(headerGO, ModernUITheme.ResolveBorder);

            GameObject titleText = CreateRuntimeText("Title", "INSPECTOR", headerGO.transform, 12, ModernUITheme.TextPrimary, font);
            titleText.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 0);
            titleText.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            ConfigureInspectorHeader(headerGO.transform, font);

            // Content Vertical Stack
            GameObject contentGO = new GameObject("Inspector_Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGO.transform.SetParent(inspColGO.transform, false);
            RectTransform cRect = contentGO.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero; cRect.anchorMax = Vector2.one;
            cRect.offsetMin = new Vector2(10, 10); cRect.offsetMax = new Vector2(-10, -42);
            var vlg = contentGO.GetComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.spacing = 10;

            // Card 1: Clip Parameters
            GameObject cardClip = new GameObject("Card_ClipMeta", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            cardClip.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(cardClip).preferredHeight = 175;
            cardClip.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(cardClip, ModernUITheme.ResolveBorder);
            var cvlg = cardClip.GetComponent<VerticalLayoutGroup>();
            cvlg.childControlWidth = true; cvlg.childControlHeight = false;
            cvlg.padding = new RectOffset(10, 10, 3, 8);
            cvlg.spacing = 5;

            CreateRuntimeText("L1", "CLIP TITLE", cardClip.transform, 11, ModernUITheme.TextSecondary, font);
            clipTitleInput = CreateRuntimeInputField("Input_ClipTitle", "Clip Title...", cardClip.transform, 0, font).GetComponent<TMP_InputField>();
            GetOrAddLayoutElement(clipTitleInput.gameObject).preferredHeight = 32;

            CreateRuntimeText("L2", "ATHLETE NAME", cardClip.transform, 11, ModernUITheme.TextSecondary, font);
            athleteNameInput = CreateRuntimeInputField("Input_Athlete", "Athlete Name...", cardClip.transform, 0, font).GetComponent<TMP_InputField>();
            GetOrAddLayoutElement(athleteNameInput.gameObject).preferredHeight = 32;

            CreateRuntimeText("L3", "COACHING NOTES", cardClip.transform, 11, ModernUITheme.TextSecondary, font);
            coachNotesInput = CreateRuntimeInputField("Input_Notes", "Observations...", cardClip.transform, 0, font).GetComponent<TMP_InputField>();
            GetOrAddLayoutElement(coachNotesInput.gameObject).preferredHeight = 32;

            // Card 2: Trimming Coordinates
            GameObject cardTrim = new GameObject("Card_TrimStats", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            cardTrim.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(cardTrim).preferredHeight = 110;
            cardTrim.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(cardTrim, ModernUITheme.ResolveBorder);
            var tvlg = cardTrim.GetComponent<VerticalLayoutGroup>();
            tvlg.childControlWidth = true; tvlg.childControlHeight = false;
            tvlg.padding = new RectOffset(10, 10, 8, 8);
            tvlg.spacing = 4;

            CreateRuntimeText("TL", "TRIM BOUNDARIES", cardTrim.transform, 11, ModernUITheme.TextAccentCyan, font).GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            inspectorTrimInText = CreateRuntimeText("Text_InspectorTrimIn", "In: 0f (00:00.00)", cardTrim.transform, 11, ModernUITheme.TextSecondary, font).GetComponent<TextMeshProUGUI>();
            inspectorTrimOutText = CreateRuntimeText("Text_InspectorTrimOut", "Out: 0f (00:00.00)", cardTrim.transform, 11, ModernUITheme.TextSecondary, font).GetComponent<TextMeshProUGUI>();
            inspectorDurationText = CreateRuntimeText("Text_InspectorDuration", "Duration: 0f (0.00s)", cardTrim.transform, 11, ModernUITheme.TextAccentGold, font).GetComponent<TextMeshProUGUI>();

            resetTrimButton = CreateRuntimeButton("Btn_ResetTrim_Inspector", "RESET TRIM BOUNDARIES", cardTrim.transform, new Vector2(0, 26), ModernUITheme.ResolveHeaderBg, font).GetComponent<Button>();
            GetOrAddLayoutElement(resetTrimButton.gameObject).preferredHeight = 26;
            resetTrimButton.onClick.AddListener(ResetTrim);

            // Card 3: Kinematic Specs
            GameObject cardSpecs = new GameObject("Card_KinematicSpecs", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            cardSpecs.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(cardSpecs).preferredHeight = 65;
            cardSpecs.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(cardSpecs, ModernUITheme.ResolveBorder);
            var svlg = cardSpecs.GetComponent<VerticalLayoutGroup>();
            svlg.childControlWidth = true; svlg.childControlHeight = false;
            svlg.padding = new RectOffset(10, 10, 8, 8);
            svlg.spacing = 4;

            inspectorFpsText = CreateRuntimeText("Text_InspectorFps", "FPS: 60.0 Native", cardSpecs.transform, 11, ModernUITheme.TextSecondary, font).GetComponent<TextMeshProUGUI>();
            inspectorSensorsText = CreateRuntimeText("Text_InspectorSensors", "Sensors: 12 IMU Trackers", cardSpecs.transform, 11, ModernUITheme.TextSecondary, font).GetComponent<TextMeshProUGUI>();

            // 1. Prominent Save Button (Quick Save to Library)
            GameObject saveBtn = CreateRuntimeButton("Btn_SaveTrim_Inspector", "SAVE TRIMMED .LSC", contentGO.transform, new Vector2(0, 40), ModernUITheme.ResolveBlueTrack, font);
            GetOrAddLayoutElement(saveBtn).preferredHeight = 40;
            saveBtn.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            ModernUITheme.ApplyButtonOutline(saveBtn, ModernUITheme.TextAccentCyan);
            saveTrimmedLscButton = saveBtn.GetComponent<Button>();
            saveTrimmedLscButton.onClick.RemoveAllListeners();
            saveTrimmedLscButton.onClick.AddListener(QuickSaveTrimmedLsc);

            // 2. Save Trimmed .LSC To Computer Button (Native File Dialog)
            GameObject saveCompBtn = CreateRuntimeButton("Btn_SaveTrimToComputer_Inspector", "SAVE TRIMMED .LSC TO COMPUTER", contentGO.transform, new Vector2(0, 40), new Color(0.12f, 0.45f, 0.60f, 1f), font);
            GetOrAddLayoutElement(saveCompBtn).preferredHeight = 40;
            saveCompBtn.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            ModernUITheme.ApplyButtonOutline(saveCompBtn, new Color(0.25f, 0.75f, 0.88f, 0.65f));
            saveTrimmedToComputerButton = saveCompBtn.GetComponent<Button>();
            saveTrimmedToComputerButton.onClick.RemoveAllListeners();
            saveTrimmedToComputerButton.onClick.AddListener(PromptSaveTrimmedLscToComputer);
        }

        private void BuildRuntimeTimelineDeck(Transform canvasT, TMP_FontAsset font)
        {
            GameObject deckGO = new GameObject("Lower_TimelineDeck", typeof(RectTransform), typeof(Image));
            deckGO.transform.SetParent(canvasT, false);
            RectTransform dRect = deckGO.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.005f, 0.005f);
            dRect.anchorMax = new Vector2(0.995f, 0.125f);
            dRect.offsetMin = dRect.offsetMax = Vector2.zero;
            deckGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(deckGO, ModernUITheme.ResolveBorder);

            // 1. Timeline Top Toolbar (~32px)
            GameObject tbGO = new GameObject("Timeline_Toolbar", typeof(RectTransform), typeof(Image));
            tbGO.transform.SetParent(deckGO.transform, false);
            RectTransform tbRect = tbGO.GetComponent<RectTransform>();
            tbRect.anchorMin = new Vector2(0, 1); tbRect.anchorMax = new Vector2(1, 1);
            tbRect.pivot = new Vector2(0.5f, 1); tbRect.anchoredPosition = Vector2.zero;
            tbRect.sizeDelta = new Vector2(0, 32);
            tbGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(tbGO, ModernUITheme.ResolveBorder);

            // Elapsed Seconds Counter Box (Left)
            GameObject tcPlate = new GameObject("Plate_SMPTE", typeof(RectTransform), typeof(Image));
            tcPlate.transform.SetParent(tbGO.transform, false);
            RectTransform tcpRect = tcPlate.GetComponent<RectTransform>();
            tcpRect.anchorMin = tcpRect.anchorMax = tcpRect.pivot = new Vector2(0, 0.5f);
            tcpRect.anchoredPosition = new Vector2(10, 0);
            tcpRect.sizeDelta = new Vector2(140, 24);
            tcPlate.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(tcPlate, ModernUITheme.ResolveBorder);

            GameObject tcBigText = CreateRuntimeText("Text_Timecode", "0.00s", tcPlate.transform, 13, Color.white, font);
            RectTransform tcbtRect = tcBigText.GetComponent<RectTransform>();
            tcbtRect.anchorMin = Vector2.zero; tcbtRect.anchorMax = Vector2.one;
            tcbtRect.offsetMin = tcbtRect.offsetMax = Vector2.zero;
            var tcbTMP = tcBigText.GetComponent<TextMeshProUGUI>();
            tcbTMP.alignment = TextAlignmentOptions.Center;
            tcbTMP.fontStyle = FontStyles.Bold;
            timecodeText = tcbTMP;

            // Center Edit Tools (Cut, Reset Trim & Auto Detect 4-Stages)
            GameObject toolsGO = new GameObject("Tools_Strip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            toolsGO.transform.SetParent(tbGO.transform, false);
            RectTransform tlRect = toolsGO.GetComponent<RectTransform>();
            tlRect.anchorMin = tlRect.anchorMax = tlRect.pivot = new Vector2(0, 0.5f);
            tlRect.anchoredPosition = new Vector2(165, 0);
            tlRect.sizeDelta = new Vector2(295, 26);
            var thlg = toolsGO.GetComponent<HorizontalLayoutGroup>();
            thlg.childControlWidth = false; thlg.childControlHeight = true;
            thlg.spacing = 6;

            GameObject cutBtnGO = CreateRuntimeButton("Btn_Cut", "✂ CUT", toolsGO.transform, new Vector2(70, 24), ModernUITheme.ResolveBlueTrack, font);
            cutButton = cutBtnGO.GetComponent<Button>();
            cutButton.onClick.AddListener(CutAtCurrentFrame);

            resetTrimButton = CreateRuntimeButton("Btn_ResetTrim", "RESET TRIM", toolsGO.transform, new Vector2(90, 24), ModernUITheme.ResolveCardBg, font).GetComponent<Button>();
            resetTrimButton.onClick.AddListener(ResetTrim);

            // Right Frame & Trim summary readout
            GameObject rightInfoGO = new GameObject("Right_Info", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rightInfoGO.transform.SetParent(tbGO.transform, false);
            RectTransform riRect = rightInfoGO.GetComponent<RectTransform>();
            riRect.anchorMin = riRect.anchorMax = riRect.pivot = new Vector2(1, 0.5f);
            riRect.anchoredPosition = new Vector2(-10, 0);
            riRect.sizeDelta = new Vector2(500, 26);
            var rihlg = rightInfoGO.GetComponent<HorizontalLayoutGroup>();
            rihlg.childControlWidth = false; rihlg.childControlHeight = true;
            rihlg.childAlignment = TextAnchor.MiddleRight;
            rihlg.spacing = 14;

            GameObject fGO = CreateRuntimeText("Text_Frame", "Frame: 0 / 0 (60 FPS)", rightInfoGO.transform, 11, ModernUITheme.TextSecondary, font);
            fGO.GetComponent<RectTransform>().sizeDelta = new Vector2(170, 24);
            frameText = fGO.GetComponent<TextMeshProUGUI>();

            GameObject trGO = CreateRuntimeText("Text_TrimInfo", "Trim Range: Full Clip", rightInfoGO.transform, 11, ModernUITheme.TextAccentGold, font);
            trGO.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 24);
            trGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Right;
            trimInfoText = trGO.GetComponent<TextMeshProUGUI>();

            // 2. Timeline Tracks Body
            GameObject bodyGO = new GameObject("Timeline_TracksBody", typeof(RectTransform));
            bodyGO.transform.SetParent(deckGO.transform, false);
            RectTransform bRect = bodyGO.GetComponent<RectTransform>();
            bRect.anchorMin = Vector2.zero; bRect.anchorMax = Vector2.one;
            bRect.offsetMin = Vector2.zero; bRect.offsetMax = new Vector2(0, -32);

            // 2B. Interactive Multi-Track Lanes & Red Playhead
            BuildRuntimeTimelineLanes(bodyGO.transform, font);
        }

        private void BuildRuntimeTrackHeaders(Transform parent, TMP_FontAsset font)
        {
            GameObject thGO = new GameObject("Track_Headers", typeof(RectTransform), typeof(Image));
            thGO.transform.SetParent(parent, false);
            RectTransform r = thGO.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 0.5f); r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(120, 0);
            thGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(thGO, ModernUITheme.ResolveBorder);

            // Ruler header spacer (Height 26px)
            GameObject sp = new GameObject("Header_RulerSpacer", typeof(RectTransform), typeof(Image));
            sp.transform.SetParent(thGO.transform, false);
            RectTransform spr = sp.GetComponent<RectTransform>();
            spr.anchorMin = new Vector2(0, 1); spr.anchorMax = new Vector2(1, 1);
            spr.pivot = new Vector2(0.5f, 1); spr.sizeDelta = new Vector2(0, 26);
            sp.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            CreateRuntimeText("Label", "TRACKS", sp.transform, 10, ModernUITheme.TextMuted, font).GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 0);

            // Track V1 Header (Height 50px)
            GameObject v1Header = CreateTrackHeaderBox("Header_V1", "V1 MOTION", "🔒 👁", ModernUITheme.ResolveBlueTrack, thGO.transform, new Vector2(0, -26), 50, font);

            // Track K1 Header (Height 45px)
            GameObject k1Header = CreateTrackHeaderBox("Header_K1", "K1 KINEMATICS", "📈 ⚙", ModernUITheme.ResolveAmberTrack, thGO.transform, new Vector2(0, -76), 45, font);

            // Track A1 Header (Height 45px)
            GameObject a1Header = CreateTrackHeaderBox("Header_A1", "A1 TELEMETRY", "M S ●", ModernUITheme.ResolveTealTrack, thGO.transform, new Vector2(0, -121), 45, font);
        }

        private GameObject CreateTrackHeaderBox(string name, string title, string badges, Color accentColor, Transform parent, Vector2 pos, float height, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1);
            r.pivot = new Vector2(0.5f, 1); r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(0, height);
            go.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(go, ModernUITheme.ResolveBorder);

            // Accent pill
            GameObject pill = new GameObject("Pill", typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(go.transform, false);
            RectTransform pr = pill.GetComponent<RectTransform>();
            pr.anchorMin = new Vector2(0, 0); pr.anchorMax = new Vector2(0, 1);
            pr.pivot = new Vector2(0, 0.5f); pr.sizeDelta = new Vector2(4, 0);
            pill.GetComponent<Image>().color = accentColor;

            GameObject t = CreateRuntimeText("Title", title, go.transform, 11, ModernUITheme.TextPrimary, font);
            t.GetComponent<RectTransform>().anchoredPosition = new Vector2(12, 8);
            t.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            GameObject b = CreateRuntimeText("Badges", badges, go.transform, 10, ModernUITheme.TextMuted, font);
            b.GetComponent<RectTransform>().anchoredPosition = new Vector2(12, -8);

            return go;
        }

        private void BuildRuntimeTimelineLanes(Transform parent, TMP_FontAsset font)
        {
            GameObject lanesArea = new GameObject("Timeline_Work_Area", typeof(RectTransform));
            lanesArea.transform.SetParent(parent, false);
            RectTransform laRect = lanesArea.GetComponent<RectTransform>();
            laRect.anchorMin = Vector2.zero; laRect.anchorMax = Vector2.one;
            laRect.offsetMin = Vector2.zero; laRect.offsetMax = Vector2.zero;

            // Ruler Bar (Height 26px)
            GameObject rulerGO = new GameObject("Timeline_Ruler", typeof(RectTransform), typeof(Image));
            rulerGO.transform.SetParent(lanesArea.transform, false);
            RectTransform rRect = rulerGO.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0, 1); rRect.anchorMax = new Vector2(1, 1);
            rRect.pivot = new Vector2(0.5f, 1); rRect.sizeDelta = new Vector2(0, 26);
            rulerGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(rulerGO, ModernUITheme.ResolveBorder);

            // Ruler tick labels
            string[] ticks = { "0.0s", "1.0s", "2.0s", "3.0s", "4.0s" };
            for (int i = 0; i < ticks.Length; i++)
            {
                float tNorm = (float)i / (ticks.Length - 1);
                GameObject tickLabel = CreateRuntimeText("Tick_" + i, ticks[i], rulerGO.transform, 10, ModernUITheme.TextMuted, font);
                RectTransform tkr = tickLabel.GetComponent<RectTransform>();
                tkr.anchorMin = new Vector2(tNorm, 0.5f); tkr.anchorMax = new Vector2(tNorm, 0.5f);
                tkr.pivot = new Vector2(0.5f, 0.5f);
                tkr.anchoredPosition = Vector2.zero;
            }

            // Track Lanes Container (Height 140px)
            GameObject lanesContainer = new GameObject("Lanes_Container", typeof(RectTransform), typeof(Image));
            lanesContainer.transform.SetParent(lanesArea.transform, false);
            RectTransform lcRect = lanesContainer.GetComponent<RectTransform>();
            lcRect.anchorMin = Vector2.zero; lcRect.anchorMax = Vector2.one;
            lcRect.offsetMin = Vector2.zero; lcRect.offsetMax = new Vector2(0, -26);
            lanesContainer.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            timelineTrackRect = lcRect;

            // Lane V1 (Resolve Blue, height 50px)
            GameObject laneV1 = new GameObject("Lane_V1", typeof(RectTransform), typeof(Image));
            laneV1.transform.SetParent(lanesContainer.transform, false);
            RectTransform lv1 = laneV1.GetComponent<RectTransform>();
            lv1.anchorMin = new Vector2(0, 1); lv1.anchorMax = new Vector2(1, 1);
            lv1.pivot = new Vector2(0.5f, 1); lv1.anchoredPosition = Vector2.zero;
            lv1.sizeDelta = new Vector2(0, 50);
            laneV1.GetComponent<Image>().color = new Color(0.12f, 0.14f, 0.18f, 1f);
            ModernUITheme.ApplyCardOutline(laneV1, ModernUITheme.ResolveBorderSubtle);

            GameObject blockV1 = new GameObject("Block_Track_V1", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            blockV1.transform.SetParent(laneV1.transform, false);
            RectTransform bv1 = blockV1.GetComponent<RectTransform>();
            bv1.anchorMin = new Vector2(0, 0.08f); bv1.anchorMax = new Vector2(1, 0.92f);
            bv1.offsetMin = bv1.offsetMax = Vector2.zero;
            blockV1.GetComponent<Image>().color = ModernUITheme.ResolveBlueTrack;

            EnsureFilmstripSlots(blockV1.transform);

            // Semi-transparent badge for clip title over filmstrip
            GameObject titleBadge = new GameObject("Badge_Title", typeof(RectTransform), typeof(Image));
            titleBadge.transform.SetParent(blockV1.transform, false);
            titleBadge.transform.SetAsLastSibling();
            RectTransform badgeRect = titleBadge.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 0.5f);
            badgeRect.anchorMax = new Vector2(0f, 0.5f);
            badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(8, 0);
            badgeRect.sizeDelta = new Vector2(180, 24);
            titleBadge.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.12f, 0.82f);
            ModernUITheme.ApplyCardOutline(titleBadge, new Color(0.25f, 0.35f, 0.50f, 0.50f));

            v1ClipTitleText = CreateRuntimeText("Text_V1ClipTitle", "No clip loaded", titleBadge.transform, 11, Color.white, font).GetComponent<TextMeshProUGUI>();
            RectTransform tr = v1ClipTitleText.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(8, 0);
            tr.offsetMax = new Vector2(-8, 0);
            v1ClipTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            v1ClipTitleText.fontStyle = FontStyles.Bold;

            // Dimmed masks for trimmed-off sections (Head & Tail)
            GameObject dimHead = new GameObject("Dim_Head", typeof(RectTransform), typeof(Image));
            dimHead.transform.SetParent(blockV1.transform, false);
            trimDimLeft = dimHead.GetComponent<RectTransform>();
            trimDimLeft.anchorMin = new Vector2(0f, 0f);
            trimDimLeft.anchorMax = new Vector2(0f, 1f);
            trimDimLeft.pivot = new Vector2(0f, 0.5f);
            trimDimLeft.offsetMin = trimDimLeft.offsetMax = Vector2.zero;
            Image dimHeadImg = dimHead.GetComponent<Image>();
            dimHeadImg.color = ModernUITheme.ResolveTrimDimmed;
            dimHeadImg.raycastTarget = false;
            dimHead.SetActive(false);

            GameObject dimTail = new GameObject("Dim_Tail", typeof(RectTransform), typeof(Image));
            dimTail.transform.SetParent(blockV1.transform, false);
            trimDimRight = dimTail.GetComponent<RectTransform>();
            trimDimRight.anchorMin = new Vector2(1f, 0f);
            trimDimRight.anchorMax = new Vector2(1f, 1f);
            trimDimRight.pivot = new Vector2(1f, 0.5f);
            trimDimRight.offsetMin = trimDimRight.offsetMax = Vector2.zero;
            Image dimTailImg = dimTail.GetComponent<Image>();
            dimTailImg.color = ModernUITheme.ResolveTrimDimmed;
            dimTailImg.raycastTarget = false;
            dimTail.SetActive(false);

            titleBadge.transform.SetAsLastSibling();

            // Scrubber Slider overlay (Spans entire lanes area for click/drag anywhere)
            GameObject sliderGO = new GameObject("Slider_Timeline", typeof(RectTransform), typeof(Slider), typeof(Image));
            sliderGO.transform.SetParent(lanesArea.transform, false);
            RectTransform sRect = sliderGO.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero; sRect.anchorMax = Vector2.one;
            sRect.offsetMin = sRect.offsetMax = Vector2.zero;

            Image sliderBgImg = sliderGO.GetComponent<Image>();
            sliderBgImg.color = Color.clear;
            sliderBgImg.raycastTarget = true;

            Slider slider = sliderGO.GetComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f; slider.value = 0f;
            timelineSlider = slider;

            // Invisible handle area
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGO.transform, false);
            RectTransform haRect = handleArea.GetComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero; haRect.anchorMax = Vector2.one;
            haRect.offsetMin = haRect.offsetMax = Vector2.zero;

            GameObject handleGO = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGO.transform.SetParent(handleArea.transform, false);
            RectTransform hRect = handleGO.GetComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(1, 1);
            Image handleImg = handleGO.GetComponent<Image>();
            handleImg.color = Color.clear;
            handleImg.raycastTarget = false;

            slider.targetGraphic = handleImg;
            slider.handleRect = hRect;

            // --- SIGNATURE DAVINCI RESOLVE RED PLAYHEAD ---
            // Full height red line spanning ruler and all tracks
            GameObject playheadGO = new GameObject("Line_Playhead", typeof(RectTransform), typeof(Image));
            playheadGO.transform.SetParent(lanesArea.transform, false);
            playheadLine = playheadGO.GetComponent<RectTransform>();
            playheadLine.anchorMin = new Vector2(0, 0); playheadLine.anchorMax = new Vector2(0, 1);
            playheadLine.pivot = new Vector2(0.5f, 0.5f);
            playheadLine.sizeDelta = new Vector2(2, 0);
            playheadLine.anchoredPosition = Vector2.zero;
            Image playheadImg = playheadGO.GetComponent<Image>();
            playheadImg.color = ModernUITheme.ResolveRedPlayhead;
            playheadImg.raycastTarget = true;

            // Red Playhead Cursor Head at Ruler
            GameObject cursorGO = new GameObject("Cursor_Playhead", typeof(RectTransform), typeof(Image));
            cursorGO.transform.SetParent(lanesArea.transform, false);
            playheadCursor = cursorGO.GetComponent<RectTransform>();
            playheadCursor.anchorMin = new Vector2(0, 1); playheadCursor.anchorMax = new Vector2(0, 1);
            playheadCursor.pivot = new Vector2(0.5f, 1);
            playheadCursor.sizeDelta = new Vector2(16, 22);
            playheadCursor.anchoredPosition = Vector2.zero;
            Image cursorImg = cursorGO.GetComponent<Image>();
            cursorImg.color = ModernUITheme.ResolveRedPlayhead;
            cursorImg.raycastTarget = true;

            SetupPlayheadMarkerVisuals(playheadCursor, playheadLine);
            SetupPlayheadMarkerEvents(playheadCursor, playheadLine);

            // Interactive Draggable In Marker (Parented to lanesArea on top of Slider_Timeline)
            GameObject markerIn = new GameObject("Marker_In", typeof(RectTransform), typeof(Image));
            markerIn.transform.SetParent(lanesArea.transform, false);
            trimInMarker = markerIn.GetComponent<RectTransform>();
            trimInMarker.anchorMin = new Vector2(0, 0); trimInMarker.anchorMax = new Vector2(0, 1);
            trimInMarker.anchoredPosition = Vector2.zero;
            SetupTrimMarkerVisuals(trimInMarker, true);
            SetupTrimMarkerEvents(trimInMarker, true);

            // Interactive Draggable Out Marker (Parented to lanesArea on top of Slider_Timeline)
            GameObject markerOut = new GameObject("Marker_Out", typeof(RectTransform), typeof(Image));
            markerOut.transform.SetParent(lanesArea.transform, false);
            trimOutMarker = markerOut.GetComponent<RectTransform>();
            trimOutMarker.anchorMin = new Vector2(1, 0); trimOutMarker.anchorMax = new Vector2(1, 1);
            trimOutMarker.anchoredPosition = Vector2.zero;
            SetupTrimMarkerVisuals(trimOutMarker, false);
            SetupTrimMarkerEvents(trimOutMarker, false);

            // DaVinci Resolve Hover Preview Card
            EnsureHoverPreviewCard(lanesArea.transform);
        }

        private void BuildRuntimeFairlightMixer(Transform parent, TMP_FontAsset font)
        {
            GameObject mixGO = new GameObject("Fairlight_Mixer", typeof(RectTransform), typeof(Image));
            mixGO.transform.SetParent(parent, false);
            RectTransform r = mixGO.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(1, 0); r.anchorMax = new Vector2(1, 1);
            r.pivot = new Vector2(1, 0.5f); r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(64, 0);
            mixGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(mixGO, ModernUITheme.ResolveBorder);

            GameObject title = CreateRuntimeText("Title", "MIXER", mixGO.transform, 10, ModernUITheme.TextPrimary, font);
            title.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 8);
            title.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            GameObject dimBtn = CreateRuntimeButton("Btn_DIM", "DIM", mixGO.transform, new Vector2(30, 18), ModernUITheme.ResolveCardBg, font);
            dimBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(8, -14);
            dimBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 9;

            // Stereo Meters Container
            GameObject meterBox = new GameObject("Stereo_Meters", typeof(RectTransform), typeof(Image));
            meterBox.transform.SetParent(mixGO.transform, false);
            RectTransform mbRect = meterBox.GetComponent<RectTransform>();
            mbRect.anchorMin = new Vector2(0.12f, 0.08f); mbRect.anchorMax = new Vector2(0.88f, 0.76f);
            mbRect.offsetMin = mbRect.offsetMax = Vector2.zero;
            meterBox.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(meterBox, ModernUITheme.ResolveBorder);

            // Channel L
            GameObject trackL = new GameObject("Track_L", typeof(RectTransform), typeof(Image));
            trackL.transform.SetParent(meterBox.transform, false);
            RectTransform tlRect = trackL.GetComponent<RectTransform>();
            tlRect.anchorMin = new Vector2(0.15f, 0.04f); tlRect.anchorMax = new Vector2(0.45f, 0.96f);
            tlRect.offsetMin = tlRect.offsetMax = Vector2.zero;
            trackL.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 1f);

            GameObject barL = new GameObject("Bar_Level_L", typeof(RectTransform), typeof(Image));
            barL.transform.SetParent(trackL.transform, false);
            vuMeterBarL = barL.GetComponent<RectTransform>();
            vuMeterBarL.anchorMin = new Vector2(0, 0); vuMeterBarL.anchorMax = new Vector2(1, 0.08f);
            vuMeterBarL.offsetMin = vuMeterBarL.offsetMax = Vector2.zero;
            barL.GetComponent<Image>().color = ModernUITheme.ResolveLevelGreen;

            // Channel R
            GameObject trackR = new GameObject("Track_R", typeof(RectTransform), typeof(Image));
            trackR.transform.SetParent(meterBox.transform, false);
            RectTransform trRect = trackR.GetComponent<RectTransform>();
            trRect.anchorMin = new Vector2(0.55f, 0.04f); trRect.anchorMax = new Vector2(0.85f, 0.96f);
            trRect.offsetMin = trRect.offsetMax = Vector2.zero;
            trackR.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 1f);

            GameObject barR = new GameObject("Bar_Level_R", typeof(RectTransform), typeof(Image));
            barR.transform.SetParent(trackR.transform, false);
            vuMeterBarR = barR.GetComponent<RectTransform>();
            vuMeterBarR.anchorMin = new Vector2(0, 0); vuMeterBarR.anchorMax = new Vector2(1, 0.08f);
            vuMeterBarR.offsetMin = vuMeterBarR.offsetMax = Vector2.zero;
            barR.GetComponent<Image>().color = ModernUITheme.ResolveLevelGreen;
        }

        private static LayoutElement GetOrAddLayoutElement(GameObject go)
        {
            if (go == null) return null;
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            return le;
        }

        private static GameObject CreateRuntimeButton(string name, string label, Transform parent, Vector2 size, Color bgColor, TMP_FontAsset font)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            ModernUITheme.ApplyButtonOutline(btnGO);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            GameObject textGO = CreateRuntimeText("Text", label, btnGO.transform, 13, ModernUITheme.TextPrimary, font);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            var tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btnGO;
        }

        private static Button CreateRuntimeStageButton(string name, bool isForward, Transform parent, Vector2 size, Color bgColor)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            ModernUITheme.ApplyButtonOutline(btnGO);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(btnGO.transform, false);
            RectTransform iRect = iconGO.GetComponent<RectTransform>();
            iRect.anchorMin = iRect.anchorMax = iRect.pivot = new Vector2(0.5f, 0.5f);
            iRect.anchoredPosition = Vector2.zero;
            iRect.sizeDelta = new Vector2(20f, 26f);

            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = isForward ? ModernUITheme.GetVectorMotionStageNextSprite() : ModernUITheme.GetVectorMotionStagePrevSprite();
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            return btn;
        }

        /// <summary>
        /// Configures the Media Pool header strip with a centered folder logo icon and bold "MEDIA POOL" label.
        /// Safely upgrades any legacy ungrouped Title or Sub children in existing scenes.
        /// </summary>
        public static void ConfigureMediaPoolHeader(Transform headerTransform, TMP_FontAsset font = null)
        {
            ConfigureColumnHeader(headerTransform, "Icon_MediaPool", LoadHeaderIconSprite("icon_folder"), "MEDIA POOL", font);
        }

        /// <summary>
        /// Configures the Inspector header strip with a centered sliders icon and bold "INSPECTOR" label.
        /// </summary>
        public static void ConfigureInspectorHeader(Transform headerTransform, TMP_FontAsset font = null)
        {
            ConfigureColumnHeader(headerTransform, "Icon_Inspector", ModernUITheme.GetVectorSlidersSprite(), "INSPECTOR", font);
        }

        private static void ConfigureColumnHeader(Transform headerTransform, string iconObjName, Sprite iconSprite, string labelText, TMP_FontAsset font = null)
        {
            if (headerTransform == null) return;

            Transform existingDirectTitle = headerTransform.Find("Title");
            if (font == null && existingDirectTitle != null)
            {
                var oldTmp = existingDirectTitle.GetComponent<TextMeshProUGUI>();
                if (oldTmp != null) font = oldTmp.font;
            }
            if (font == null)
            {
                font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }

            void RemoveChild(Transform child)
            {
                if (child == null) return;
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }

            RemoveChild(headerTransform.Find("Sub"));
            RemoveChild(existingDirectTitle);

            Transform groupT = headerTransform.Find("Title_Group");
            GameObject groupGO;
            if (groupT == null)
            {
                groupGO = new GameObject("Title_Group", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                groupGO.transform.SetParent(headerTransform, false);
                groupT = groupGO.transform;
            }
            else
            {
                groupGO = groupT.gameObject;
            }

            RectTransform groupRect = groupGO.GetComponent<RectTransform>();
            groupRect.anchorMin = new Vector2(0.5f, 0.5f);
            groupRect.anchorMax = new Vector2(0.5f, 0.5f);
            groupRect.pivot = new Vector2(0.5f, 0.5f);
            groupRect.anchoredPosition = Vector2.zero;

            var hlg = groupGO.GetComponent<HorizontalLayoutGroup>() ?? groupGO.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 7f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var csf = groupGO.GetComponent<ContentSizeFitter>() ?? groupGO.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Transform iconT = groupT.Find(iconObjName);
            GameObject iconGO = iconT != null
                ? iconT.gameObject
                : new GameObject(iconObjName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            if (iconT == null) iconGO.transform.SetParent(groupT, false);
            iconGO.transform.SetSiblingIndex(0);

            var iconLayout = GetOrAddLayoutElement(iconGO);
            iconLayout.preferredWidth = 15f;
            iconLayout.preferredHeight = 15f;
            iconLayout.minWidth = 15f;
            iconLayout.minHeight = 15f;

            var iconImg = iconGO.GetComponent<Image>() ?? iconGO.AddComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
            iconImg.color = ModernUITheme.TextAccentCyan;
            iconImg.raycastTarget = false;

            Transform titleT = groupT.Find("Title");
            GameObject titleGO = titleT != null
                ? titleT.gameObject
                : CreateRuntimeText("Title", labelText, groupT, 12, ModernUITheme.TextPrimary, font);
            titleGO.transform.SetSiblingIndex(1);
            var titleTMP = titleGO.GetComponent<TextMeshProUGUI>();
            if (titleTMP != null)
            {
                if (font != null) titleTMP.font = font;
                titleTMP.text = labelText;
                titleTMP.fontSize = 12;
                titleTMP.fontStyle = FontStyles.Bold;
                titleTMP.color = ModernUITheme.TextPrimary;
                titleTMP.alignment = TextAlignmentOptions.Center;
                titleTMP.enableWordWrapping = false;
            }
        }

        public static string CleanEditorGlyphText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text
                .Replace("🎬", "")
                .Replace("📂", "")
                .Replace("📁", "")
                .Replace("⚙", "")
                .Replace("🔁", "")
                .Replace("↺", "")
                .Replace("⟳", "")
                .Replace("✂", "")
                .Replace("❚", "")
                .Replace("▶", "")
                .Replace("◀", "")
                .Replace("＋", "")
                .Replace("🔒", "")
                .Replace("👁", "")
                .Replace("📈", "")
                .Replace("\u25A1", "")
                .Replace("\uFFFD", "")
                .Trim();
        }

        public static void AttachOrUpdateButtonIcon(
            GameObject btnGO,
            Sprite iconSprite,
            Color iconColor,
            string cleanText = null,
            Color? textColor = null,
            float iconSize = 14f,
            float spacing = 6f,
            int? fontSizeOverride = null)
        {
            if (btnGO == null) return;

            TextMeshProUGUI existingTmp = btnGO.GetComponentInChildren<TextMeshProUGUI>();
            if (cleanText == null && existingTmp != null)
            {
                cleanText = CleanEditorGlyphText(existingTmp.text);
            }
            else if (cleanText != null)
            {
                cleanText = CleanEditorGlyphText(cleanText);
            }

            Color effectiveTextColor = textColor ?? (existingTmp != null ? existingTmp.color : ModernUITheme.TextPrimary);
            float effectiveFontSize = fontSizeOverride ?? ((existingTmp != null && existingTmp.fontSize > 0) ? existingTmp.fontSize : 12f);
            FontStyles effectiveStyle = existingTmp != null ? existingTmp.fontStyle : FontStyles.Bold;

            Transform rowT = btnGO.transform.Find("Content_Row");
            GameObject rowGO;
            if (rowT != null)
            {
                rowGO = rowT.gameObject;
            }
            else
            {
                rowGO = new GameObject("Content_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                rowGO.transform.SetParent(btnGO.transform, false);
            }

            RectTransform rowRect = rowGO.GetComponent<RectTransform>();
            rowRect.anchorMin = Vector2.zero;
            rowRect.anchorMax = Vector2.one;
            rowRect.offsetMin = new Vector2(6f, 0f);
            rowRect.offsetMax = new Vector2(-6f, 0f);

            HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>() ?? rowGO.AddComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = spacing;

            Transform iconT = rowGO.transform.Find("Icon");
            GameObject iconGO;
            if (iconT != null)
            {
                iconGO = iconT.gameObject;
            }
            else
            {
                iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGO.transform.SetParent(rowGO.transform, false);
            }
            iconGO.transform.SetSiblingIndex(0);

            RectTransform iconRect = iconGO.GetComponent<RectTransform>();
            iconRect.sizeDelta = new Vector2(iconSize, iconSize);

            Image iconImg = iconGO.GetComponent<Image>() ?? iconGO.AddComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
            iconImg.color = iconColor;
            iconImg.raycastTarget = false;
            iconGO.SetActive(iconSprite != null);

            Transform textT = rowGO.transform.Find("Text") ?? btnGO.transform.Find("Text");
            GameObject textGO;
            if (textT != null)
            {
                textGO = textT.gameObject;
                if (textGO.transform.parent != rowGO.transform)
                {
                    textGO.transform.SetParent(rowGO.transform, false);
                }
            }
            else
            {
                textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                textGO.transform.SetParent(rowGO.transform, false);
            }
            textGO.transform.SetSiblingIndex(1);

            TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font != null) tmp.font = font;
            tmp.text = cleanText ?? "";
            tmp.color = effectiveTextColor;
            tmp.fontSize = effectiveFontSize;
            tmp.fontStyle = effectiveStyle;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;

            Vector2 pref = tmp.GetPreferredValues(tmp.text);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            float btnW = btnGO.GetComponent<RectTransform>() != null ? btnGO.GetComponent<RectTransform>().rect.width : 0f;
            float maxTextW = btnW > (iconSize + spacing + 18f) ? (btnW - iconSize - spacing - 14f) : (pref.x + 4f);
            tr.sizeDelta = new Vector2(Mathf.Min(pref.x + 4f, maxTextW), iconSize + 6f);

            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);
        }

        public static void ConfigureClipThumbIcon(Transform cardTransform)
        {
            if (cardTransform == null) return;
            Transform thumbT = cardTransform.Find("Icon_Thumb");
            if (thumbT == null) return;

            Transform oldLabel = thumbT.Find("Icon_Label");
            if (oldLabel != null)
            {
                if (Application.isPlaying) Destroy(oldLabel.gameObject);
                else DestroyImmediate(oldLabel.gameObject);
            }

            Transform iconT = thumbT.Find("Icon_Clip");
            GameObject iconGO;
            if (iconT != null)
            {
                iconGO = iconT.gameObject;
            }
            else
            {
                iconGO = new GameObject("Icon_Clip", typeof(RectTransform), typeof(Image));
                iconGO.transform.SetParent(thumbT, false);
            }

            RectTransform rt = iconGO.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(28f, 28f);

            Image img = iconGO.GetComponent<Image>() ?? iconGO.AddComponent<Image>();
            img.sprite = ModernUITheme.GetVectorFilmClipSprite();
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
        }

        public static void ConfigureLoopToggleVisuals(Transform toggleTransform)
        {
            if (toggleTransform == null) return;

            RectTransform togRT = toggleTransform.GetComponent<RectTransform>();
            if (togRT != null && togRT.sizeDelta.x < 98f)
            {
                togRT.sizeDelta = new Vector2(98f, togRT.sizeDelta.y > 0 ? togRT.sizeDelta.y : 34f);
            }

            Transform checkmarkT = toggleTransform.Find("Background/Checkmark");
            if (checkmarkT != null)
            {
                var cmImg = checkmarkT.GetComponent<Image>();
                if (cmImg != null)
                {
                    cmImg.sprite = ModernUITheme.GetVectorCheckmarkSprite();
                    cmImg.preserveAspect = true;
                    cmImg.color = ModernUITheme.TextAccentMint;
                }
            }

            Transform iconT = toggleTransform.Find("Icon_Loop");
            GameObject iconGO;
            if (iconT != null)
            {
                iconGO = iconT.gameObject;
            }
            else
            {
                iconGO = new GameObject("Icon_Loop", typeof(RectTransform), typeof(Image));
                iconGO.transform.SetParent(toggleTransform, false);
            }
            iconGO.transform.SetSiblingIndex(1);

            RectTransform ir = iconGO.GetComponent<RectTransform>();
            ir.sizeDelta = new Vector2(14f, 14f);
            Image loopImg = iconGO.GetComponent<Image>() ?? iconGO.AddComponent<Image>();
            loopImg.sprite = ModernUITheme.GetVectorLoopSprite();
            loopImg.preserveAspect = true;
            loopImg.color = ModernUITheme.TextAccentMint;
            loopImg.raycastTarget = false;

            Transform labelT = toggleTransform.Find("Label");
            if (labelT != null)
            {
                labelT.SetSiblingIndex(2);
                var tmp = labelT.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.text = "Loop";
                    tmp.alignment = TextAlignmentOptions.MidlineLeft;
                }
                RectTransform lr = labelT.GetComponent<RectTransform>();
                if (lr != null) lr.sizeDelta = new Vector2(36f, 20f);
            }
        }

        public static void ConfigureEmptyPromptVisuals(Transform promptTransform)
        {
            if (promptTransform == null) return;

            Transform existingIcon = promptTransform.Find("Icon_EmptyFolder");
            if (existingIcon != null)
            {
                if (Application.isPlaying) Destroy(existingIcon.gameObject);
                else DestroyImmediate(existingIcon.gameObject);
            }

            Transform promptTextT = promptTransform.Find("Prompt_Text");
            if (promptTextT != null)
            {
                var tmp = promptTextT.GetComponent<TextMeshProUGUI>();
                if (tmp != null && !string.IsNullOrEmpty(tmp.text))
                {
                    tmp.text = tmp.text.Replace("📂 ", "").Replace("📂", "").Replace("＋ ", "+ ");
                }
                RectTransform ptRect = promptTextT.GetComponent<RectTransform>();
                if (ptRect != null)
                {
                    ptRect.offsetMin = Vector2.zero;
                    ptRect.offsetMax = Vector2.zero;
                }
            }
        }

        public void ApplyEditorIcons(Transform canvasRoot)
        {
            if (canvasRoot == null) return;

            ApplyEditorIconsToCanvas(canvasRoot);
            UpdatePlayPauseButtonVisuals(isPlaying);
        }

        public static void ApplyEditorIconsToCanvas(Transform canvasRoot)
        {
            if (canvasRoot == null) return;

            Transform FindChildRecursive(Transform p, string target)
            {
                if (p.name == target) return p;
                for (int i = 0; i < p.childCount; i++)
                {
                    var res = FindChildRecursive(p.GetChild(i), target);
                    if (res != null) return res;
                }
                return null;
            }

            ConfigureMediaPoolHeader(FindChildRecursive(canvasRoot, "Header_MediaPool"));
            ConfigureInspectorHeader(FindChildRecursive(canvasRoot, "Header_Inspector"));
            ConfigureClipThumbIcon(FindChildRecursive(canvasRoot, "Card_ActiveClip"));
            ConfigureEmptyPromptVisuals(FindChildRecursive(canvasRoot, "Placeholder_Prompt"));
            ConfigureLoopToggleVisuals(FindChildRecursive(canvasRoot, "Toggle_LoopTrim"));

            Transform backBtnT = FindChildRecursive(canvasRoot, "Btn_BackToMain");
            if (backBtnT != null)
            {
                AttachOrUpdateButtonIcon(backBtnT.gameObject, ModernUITheme.GetVectorBackArrowSprite(), ModernUITheme.TextPrimary, "COACH", ModernUITheme.TextPrimary, 12f, 5f, 12);
            }

            Transform guideBtnT = FindChildRecursive(canvasRoot, "Btn_Guide");
            if (guideBtnT != null)
            {
                RectTransform gRT = guideBtnT.GetComponent<RectTransform>();
                if (gRT != null && gRT.sizeDelta.x < 84f) gRT.sizeDelta = new Vector2(84f, gRT.sizeDelta.y > 0 ? gRT.sizeDelta.y : 30f);
                AttachOrUpdateButtonIcon(guideBtnT.gameObject, ModernUITheme.GetVectorHelpSprite(), ModernUITheme.TextAccentCyan, "GUIDE", ModernUITheme.TextPrimary, 13f, 5f, 12);
            }

            Transform importBtnT = FindChildRecursive(canvasRoot, "Btn_ImportSessionMotion");
            if (importBtnT != null)
            {
                AttachOrUpdateButtonIcon(importBtnT.gameObject, ModernUITheme.GetVectorImportSprite(), Color.white, null, Color.white, 14f, 6f, 12);
            }

            Transform resetSessBtnT = FindChildRecursive(canvasRoot, "Btn_ResetSession_Pool");
            if (resetSessBtnT != null)
            {
                AttachOrUpdateButtonIcon(resetSessBtnT.gameObject, LoadHeaderIconSprite("icon_reset"), ModernUITheme.TextPrimary, "START NEW SESSION", ModernUITheme.TextPrimary, 14f, 6f, 12);
            }

            Transform browseBtnT = FindChildRecursive(canvasRoot, "Btn_OpenClip_Pool");
            if (browseBtnT != null)
            {
                AttachOrUpdateButtonIcon(browseBtnT.gameObject, LoadHeaderIconSprite("icon_folder"), ModernUITheme.TextAccentCyan, "BROWSE .LSC FILE...", ModernUITheme.TextPrimary, 14f, 6f, 12);
            }

            Transform resetCamBtnT = FindChildRecursive(canvasRoot, "Btn_ResetCamera");
            if (resetCamBtnT != null)
            {
                RectTransform rcRT = resetCamBtnT.GetComponent<RectTransform>();
                if (rcRT != null && rcRT.sizeDelta.x < 112f) rcRT.sizeDelta = new Vector2(112f, rcRT.sizeDelta.y > 0 ? rcRT.sizeDelta.y : 24f);
                Transform vpBarT = resetCamBtnT.parent;
                if (vpBarT != null)
                {
                    RectTransform vbRT = vpBarT.GetComponent<RectTransform>();
                    if (vbRT != null && vbRT.sizeDelta.x < 126f) vbRT.sizeDelta = new Vector2(126f, vbRT.sizeDelta.y > 0 ? vbRT.sizeDelta.y : 26f);
                }
                AttachOrUpdateButtonIcon(resetCamBtnT.gameObject, LoadHeaderIconSprite("icon_reset"), ModernUITheme.TextPrimary, "RESET VIEW", ModernUITheme.TextPrimary, 12f, 5f, 11);
            }

            Transform playBtnT = FindChildRecursive(canvasRoot, "Btn_PlayPause");
            if (playBtnT != null)
            {
                AttachOrUpdateButtonIcon(playBtnT.gameObject, ModernUITheme.GetVectorPlaySprite(), Color.white, "PLAY", Color.white, 13f, 6f, 12);
            }

            Transform cutBtnT = FindChildRecursive(canvasRoot, "Btn_Cut");
            if (cutBtnT != null)
            {
                RectTransform cRT = cutBtnT.GetComponent<RectTransform>();
                if (cRT != null && cRT.sizeDelta.x < 74f) cRT.sizeDelta = new Vector2(74f, cRT.sizeDelta.y > 0 ? cRT.sizeDelta.y : 24f);
                AttachOrUpdateButtonIcon(cutBtnT.gameObject, ModernUITheme.GetVectorScissorsSprite(), Color.white, "CUT", ModernUITheme.TextPrimary, 13f, 5f, 12);
            }

            Transform resetTrimToolbarT = FindChildRecursive(canvasRoot, "Btn_ResetTrim") ?? FindChildRecursive(canvasRoot, "Btn_ResetTrim_Toolbar");
            if (resetTrimToolbarT != null)
            {
                RectTransform rtRT = resetTrimToolbarT.GetComponent<RectTransform>();
                if (rtRT != null && rtRT.sizeDelta.x < 108f) rtRT.sizeDelta = new Vector2(108f, rtRT.sizeDelta.y > 0 ? rtRT.sizeDelta.y : 24f);
                AttachOrUpdateButtonIcon(resetTrimToolbarT.gameObject, LoadHeaderIconSprite("icon_reset"), ModernUITheme.TextPrimary, "RESET TRIM", ModernUITheme.TextPrimary, 12f, 5f, 11);
            }

            Transform resetTrimInspT = FindChildRecursive(canvasRoot, "Btn_ResetTrim_Inspector");
            if (resetTrimInspT != null)
            {
                AttachOrUpdateButtonIcon(resetTrimInspT.gameObject, LoadHeaderIconSprite("icon_reset"), ModernUITheme.TextSecondary, "RESET TRIM BOUNDARIES", ModernUITheme.TextSecondary, 12f, 5f, 11);
            }

            Transform saveTrimBtnT = FindChildRecursive(canvasRoot, "Btn_SaveTrim_Inspector");
            if (saveTrimBtnT != null)
            {
                AttachOrUpdateButtonIcon(saveTrimBtnT.gameObject, ModernUITheme.GetVectorSaveSprite(), Color.white, "SAVE TRIMMED .LSC", Color.white, 14f, 6f, 12);
            }

            Transform saveCompBtnT = FindChildRecursive(canvasRoot, "Btn_SaveTrimToComputer_Inspector");
            if (saveCompBtnT != null)
            {
                AttachOrUpdateButtonIcon(saveCompBtnT.gameObject, LoadHeaderIconSprite("icon_folder"), Color.white, "SAVE TRIMMED .LSC TO COMPUTER", Color.white, 14f, 6f, 11);
            }
        }

        private static Sprite LoadHeaderIconSprite(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) return null;
            Sprite s = Resources.Load<Sprite>("Icons/" + iconName);
            if (s != null) return s;
#if UNITY_EDITOR
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/" + iconName + ".png");
            if (s != null) return s;
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI Images/" + iconName + ".png");
            if (s != null) return s;
#endif
            return null;
        }

        private static GameObject CreateRuntimeText(string name, string text, Transform parent, int fontSize, Color color, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Left;
            return go;
        }

        private static GameObject CreateRuntimeInputField(string name, string placeholder, Transform parent, float width, TMP_FontAsset font)
        {
            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGO.transform.SetParent(parent, false);
            RectTransform rect = inputGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, 42);

            inputGO.GetComponent<Image>().color = ModernUITheme.InputBg;
            ModernUITheme.ApplyCardOutline(inputGO, ModernUITheme.InputBorder);

            GameObject textGO = CreateRuntimeText("Text", "", inputGO.transform, 13, ModernUITheme.TextPrimary, font);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(10, 7); tr.offsetMax = new Vector2(-10, -3);

            GameObject phGO = CreateRuntimeText("Placeholder", placeholder, inputGO.transform, 13, ModernUITheme.TextMuted, font);
            RectTransform phr = phGO.GetComponent<RectTransform>();
            phr.anchorMin = Vector2.zero; phr.anchorMax = Vector2.one;
            phr.offsetMin = new Vector2(10, 7); phr.offsetMax = new Vector2(-10, -3);

            TMP_InputField input = inputGO.GetComponent<TMP_InputField>();
            input.textComponent = textGO.GetComponent<TextMeshProUGUI>();
            input.placeholder = phGO.GetComponent<TextMeshProUGUI>();
            return inputGO;
        }

        private static void CreateRuntimeSeparator(Transform parent)
        {
            GameObject sepGO = new GameObject("Sep", typeof(RectTransform), typeof(Image));
            sepGO.transform.SetParent(parent, false);
            RectTransform r = sepGO.GetComponent<RectTransform>();
            r.sizeDelta = new Vector2(2, 28);
            sepGO.GetComponent<Image>().color = ModernUITheme.PanelBorder;
        }

        #endregion
    }

    /// <summary>
    /// Helper component to bridge Unity's IPointerMoveHandler onto the timeline slider
    /// since EventTriggerType does not have a PointerMove enum value.
    /// </summary>
    public class TimelinePointerMoveHook : MonoBehaviour, UnityEngine.EventSystems.IPointerMoveHandler
    {
        public System.Action<UnityEngine.EventSystems.PointerEventData> onPointerMove;

        public void OnPointerMove(UnityEngine.EventSystems.PointerEventData eventData)
        {
            onPointerMove?.Invoke(eventData);
        }
    }
}
