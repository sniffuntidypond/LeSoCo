using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using LeSoCo.Serialization;
using LeSoCo.UI;
using LeSoCo.VideoEditor;
using LeSoCo.PoseAssess;

namespace LeSoCo.SplitScreen
{
    /// <summary>
    /// Master coordinator for the Coach and Trainee Split-Screen motion analysis experience.
    /// Manages dual 3D viewports, synchronized motion scrubbing, independent/linked camera orbiting,
    /// dynamic .lsc loading for Coach and Trainee, frame timing offsets, and playback transport controls.
    /// </summary>
    public class CoachTraineeSplitScreenController : MonoBehaviour
    {
        public static CoachTraineeSplitScreenController Instance { get; private set; }

        [Header("3D Avatars")]
        public Animator traineeAnimator;
        public Animator coachAnimator;
        public GameObject traineeAvatarRoot;
        public GameObject coachAvatarRoot;
        [Tooltip("Humanoid Avatar asset used to rig both trainee and coach models for skeletal posing.")]
        public Avatar humanoidAvatarAsset;

        [Header("Split Viewport Cameras")]
        public Camera traineeCamera;
        public Camera coachCamera;
        public SplitScreenOrbitCamera traineeOrbitCam;
        public SplitScreenOrbitCamera coachOrbitCam;
        [Tooltip("Full-screen clearing camera that purges GPU frame buffers to prevent previous scene ghosting.")]
        public Camera backgroundClearCamera;

        [Header("Coach Screen UI")]
        [Tooltip("The primary button on the coach screen to pick and load an .lsc coach motion benchmark.")]
        public Button loadCoachButton;
        public TextMeshProUGUI coachTitleText;
        public TextMeshProUGUI coachAthleteText;
        public TextMeshProUGUI coachFramesText;
        public Image coachIndicatorBadge;

        [Header("Trainee Screen UI")]
        public Button loadTraineeButton;
        public TextMeshProUGUI traineeTitleText;
        public TextMeshProUGUI traineeAthleteText;
        public TextMeshProUGUI traineeFramesText;
        public Image traineeIndicatorBadge;

        [Header("Empty State Prompts")]
        [Tooltip("Warning placeholder shown when no Trainee .lsc motion clip has been imported.")]
        public GameObject traineePrompt;
        [Tooltip("Warning placeholder shown when no Coach .lsc motion clip has been imported.")]
        public GameObject coachPrompt;

        [Header("Playback & Scrubbing Deck")]
        public const float BottomTimelineDeckHeight = 136f;
        public const float TimelineOuterMargin = 20f;
        public const float TimelineCenterHalfGap = 20f;
        public SplitScreenTimelineBar traineeTimelineBar;
        public SplitScreenTimelineBar coachTimelineBar;
        public Slider timelineSlider;
        public Button playPauseButton;
        public TextMeshProUGUI playPauseButtonText;
        public Button jumpInButton;
        public Button prevStageButton;
        public Button stepBackButton;
        public Button stepForwardButton;
        public Button nextStageButton;
        public Button jumpOutButton;
        public Button autoDetectStagesButton;
        public Button jumpPrevStageButton => prevStageButton;
        public Button jumpNextStageButton => nextStageButton;
        public Toggle loopToggle;
        public bool isUserScrubbing = false;

        [Header("4-Stage Motion Detection (Coach & Trainee)")]
        public KickStageDetectionResult coachDetectionResult = null;
        public KickStageDetectionResult traineeDetectionResult = null;
        public KickStageDetectionResult ActiveDetectionResult { get; set; } = null;
        public LeSoCoClip ActiveClip { get; set; } = null;
        public bool hasDetectedCoachStages => coachDetectionResult != null && coachDetectionResult.success;
        public bool hasDetectedTraineeStages => traineeDetectionResult != null && traineeDetectionResult.success;
        public bool hasDetectedStages => hasDetectedCoachStages || hasDetectedTraineeStages;
        public bool hasUserAutoDetectedStages =>
            (HandoffCoachAutoDetected && hasDetectedCoachStages) ||
            (HandoffTraineeAutoDetected && hasDetectedTraineeStages);

        [Header("Playback Speed Buttons")]
        public Button speedQuarterBtn;
        public Button speedHalfBtn;
        public Button speedNormalBtn;
        public Button speedDoubleBtn;

        [Header("Time & Sync Readouts")]
        public TextMeshProUGUI timecodeText;
        public TextMeshProUGUI frameCounterText;
        public TextMeshProUGUI statusBannerText;

        [Header("Motion Synchronization Offset")]
        public Button offsetMinusBtn;
        public Button offsetPlusBtn;
        public Button offsetResetBtn;
        public TextMeshProUGUI offsetText;

        [Header("Top Navigation & View Controls")]
        public Button backToMainButton;
        public Button syncCamerasButton;
        public TextMeshProUGUI syncCamerasButtonText;
        public Button resetCamerasButton;
        [Tooltip("Button in top navbar or timeline deck to reset the active split screen session.")]
        public Button resetSessionButton;
        [Tooltip("Generic reset button reference (aliases resetSessionButton or offsetResetBtn).")]
        public Button resetButton;
        [Tooltip("Button in top navbar to open or replay the interactive tutorial.")]
        public Button tutorialButton;
        [Tooltip("Onboarding walkthrough tutorial controller for split screen.")]
        public CoachTraineeSplitScreenTutorialController tutorialController;

        public enum SplitScreenTargetSide { Trainee, Coach }

        [Header("Active Screen Selection & Handoff")]
        [Tooltip("Tracks which screen side (Trainee or Coach) the user last clicked. Whichever side was last clicked is highlighted and imported back into the studio upon return.")]
        public SplitScreenTargetSide lastClickedSide = SplitScreenTargetSide.Coach;
        public const string PREF_KEY_SPLITSCREEN_ACTIVE_TARGET = "LeSoCo_SplitScreen_ActiveTarget";

        [Header("Screen Selection Visual Highlights")]
        public GameObject traineeSelectionFrame;
        public GameObject coachSelectionFrame;

        [Header("UI Visibility & Immersive Mode")]
        [Tooltip("Root top navbar GameObject containing brand title, navigation, and view controls.")]
        public GameObject topNavbar;
        [Tooltip("Root overlay HUD container for trainee information card and load controls.")]
        public GameObject traineeHUD;
        [Tooltip("Root overlay HUD container for coach benchmark card and load controls.")]
        public GameObject coachHUD;
        [Tooltip("Root bottom timeline deck containing scrubber, transport buttons, and timecodes.")]
        public GameObject bottomTimelineDeck;
        [Tooltip("Center vertical divider separating trainee and coach viewports.")]
        public GameObject centerDivider;
        [Tooltip("Top navbar button to toggle UI visibility on and off.")]
        public Button toggleUIButton;
        public TextMeshProUGUI toggleUIButtonText;
        [Tooltip("Toggle in transport bar to automatically hide all HUD overlays when playing motion.")]
        public Toggle hideUIOnPlayToggle;
        [Tooltip("Floating button visible only when UI is hidden to easily restore full controls.")]
        public Button floatingShowUIButton;
        [HideInInspector]
        public Button unhideUIButton;
        [Tooltip("Whether the UI overlays are currently hidden.")]
        public bool isUIHidden = false;
        [Tooltip("When enabled, playing motion automatically hides the UI, restoring it upon pause.")]
        public bool autoHideUIOnPlay = false;
        public const string PREF_KEY_HIDE_UI_ON_PLAY = "LeSoCo_SplitScreen_HideUIOnPlay";
        private bool wasHiddenByPlay = false;
        private Coroutine uiTransitionCoroutine = null;

        [Header("Floating Error Notification")]
        [Tooltip("Floating error notification banner displayed when an action fails (e.g., pressing play in hidden UI mode without motion).")]
        public RectTransform floatingErrorBanner;
        public TextMeshProUGUI floatingErrorText;
        private Coroutine floatingErrorCoroutine;
        private Coroutine playErrorFlashCoroutine;

        [Header("Athlete Height & Head Reference Line")]
        [Tooltip("Physical body height for Trainee avatar in centimeters (default 175 cm).")]
        public float traineeHeightCm = 175f;
        [Tooltip("Physical body height for Coach avatar in centimeters (default 180 cm).")]
        public float coachHeightCm = 180f;
        [Tooltip("Whether the red horizontal head reference line is displayed across both split viewports.")]
        public bool isHeadReferenceLineEnabled = true;

        [Header("Athlete Biometrics (Weight & Age)")]
        [Tooltip("Physical body weight for Trainee avatar in kilograms (default 70 kg).")]
        public float traineeWeightKg = 70f;
        [Tooltip("Physical body weight for Coach benchmark avatar in kilograms (default 75 kg).")]
        public float coachWeightKg = 75f;
        [Tooltip("Age of Trainee athlete in years (default 24 years).")]
        public int traineeAgeYears = 24;
        [Tooltip("Age of Coach benchmark in years (default 32 years).")]
        public int coachAgeYears = 32;

        public const string PREF_KEY_TRAINEE_HEIGHT = "LeSoCo_SplitScreen_TraineeHeight";
        public const string PREF_KEY_COACH_HEIGHT = "LeSoCo_SplitScreen_CoachHeight";
        public const string PREF_KEY_TRAINEE_WEIGHT = "LeSoCo_SplitScreen_TraineeWeight";
        public const string PREF_KEY_COACH_WEIGHT = "LeSoCo_SplitScreen_CoachWeight";
        public const string PREF_KEY_TRAINEE_AGE = "LeSoCo_SplitScreen_TraineeAge";
        public const string PREF_KEY_COACH_AGE = "LeSoCo_SplitScreen_CoachAge";
        public const string PREF_KEY_HEAD_LINE_ENABLED = "LeSoCo_SplitScreen_HeadLineEnabled";

        [Header("Height & Biometrics UI Controls")]
        [Tooltip("Button on Trainee HUD card to open height/biometrics input pop-up.")]
        public Button traineeHeightButton;
        public TextMeshProUGUI traineeHeightButtonText;
        [Tooltip("Button on Coach HUD card to open height/biometrics input pop-up.")]
        public Button coachHeightButton;
        public TextMeshProUGUI coachHeightButtonText;
        [Tooltip("Button in top navbar to open the athlete biometrics pop-up modal.")]
        public Button biometricsButton;
        public TextMeshProUGUI biometricsButtonText;
        [Tooltip("Button in top navbar to toggle the red head reference line.")]
        public Button toggleHeadLineButton;
        public TextMeshProUGUI toggleHeadLineButtonText;

        [Header("Head Comparison Reference Lines")]
        [Tooltip("The red reference line RectTransform for Coach (right viewport).")]
        public RectTransform coachHeadReferenceLine;
        [Tooltip("The badge/label on Coach reference line showing coach head height.")]
        public TextMeshProUGUI coachHeadReferenceLineText;
        [Tooltip("The red reference line RectTransform for Trainee (left viewport).")]
        public RectTransform traineeHeadReferenceLine;
        [Tooltip("The badge/label on Trainee reference line showing trainee head height and comparison delta.")]
        public TextMeshProUGUI traineeHeadReferenceLineText;

        // Legacy backwards compatibility aliases
        [HideInInspector]
        public RectTransform headReferenceLine;
        [HideInInspector]
        public TextMeshProUGUI headReferenceLineText;

        [Header("Biometrics & Height Input Pop-up Modal")]
        [Tooltip("The modal pop-up GameObject used to input athlete biometrics (weight, age, height).")]
        public GameObject heightInputPopup;
        public TextMeshProUGUI heightPopupTitleText;
        public TextMeshProUGUI biometricsBmiText;
        public Button heightPopupSaveBtn;
        public Button heightPopupCancelBtn;
        public Button heightPopupCloseBtn;

        // Height inputs & steppers
        public TMP_InputField heightInputField;
        public Button heightPopupMinus5Btn;
        public Button heightPopupMinus1Btn;
        public Button heightPopupPlus1Btn;
        public Button heightPopupPlus5Btn;

        // Weight inputs & steppers
        public TMP_InputField weightInputField;
        public Button weightPopupMinus5Btn;
        public Button weightPopupMinus1Btn;
        public Button weightPopupPlus1Btn;
        public Button weightPopupPlus5Btn;

        // Age inputs & steppers
        public TMP_InputField ageInputField;
        public Button agePopupMinus5Btn;
        public Button agePopupMinus1Btn;
        public Button agePopupPlus1Btn;
        public Button agePopupPlus5Btn;

        private SplitScreenTargetSide currentEditingHeightSide = SplitScreenTargetSide.Trainee;

        [Header("Loading Screen Transition")]
        public GameObject loadingScreenOverlay;
        public CanvasGroup loadingCanvasGroup;
        public RectTransform loadingFillBar;
        public RectTransform loadingTopFillBar;
        public TextMeshProUGUI loadingPercentText;
        public TextMeshProUGUI loadingStatusText;
        public TextMeshProUGUI loadingSceneTargetText;
        public RectTransform loadingSpinnerRect;

        [Header("Scene Navigation")]
        public string mainSceneName = "LeSoCo_v4.0.0";
        public const string PREF_KEY_SPLITSCREEN_PREVIOUS_SCENE = "LeSoCo_SplitScreen_PreviousScene";
        public const string SPLIT_SCREEN_SCENE_NAME = "CoachTraineeSplitScreen";

        // Session Handoff (Cross-scene data persistence)
        public const string PREF_KEY_RETURNING_FROM_SPLITSCREEN = "LeSoCo_ReturningFromSplitScreen";
        public static bool IsReturningFromSplitScreen = false;
        public static LeSoCoClip HandoffCoachClip = null;
        public static LeSoCoClip HandoffTraineeClip = null;
        public static string HandoffCoachPath = null;
        public static string HandoffTraineePath = null;
        public static string HandoffActiveMode = "Coach";
        public static string HandoffTitle = "";
        public static string HandoffAthlete = "";
        public static bool HandoffHasRecordedThisSession = false;
        public static bool HandoffCoachAutoDetected = false;
        public static KickStageDetectionResult HandoffCoachDetectionResult = null;
        public static bool HandoffTraineeAutoDetected = false;
        public static KickStageDetectionResult HandoffTraineeDetectionResult = null;
        private static bool isClearingHandoff = false;

        public static void ClearCoachAutoDetectHandoff()
        {
            HandoffCoachAutoDetected = false;
            HandoffCoachDetectionResult = null;
            MotionStagePlayingPopup.ClearCoachStages();
        }

        public static void ClearTraineeAutoDetectHandoff()
        {
            HandoffTraineeAutoDetected = false;
            HandoffTraineeDetectionResult = null;
            MotionStagePlayingPopup.ClearTraineeStages();
        }

        public static void ClearAllAutoDetectHandoff()
        {
            HandoffCoachAutoDetected = false;
            HandoffCoachDetectionResult = null;
            HandoffTraineeAutoDetected = false;
            HandoffTraineeDetectionResult = null;
            MotionStagePlayingPopup.ClearStages();
        }
        private bool isResettingSession = false;

        /// <summary>
        /// Resets all Split Screen cross-scene session handoff buffers for a fresh session.
        /// </summary>
        public static void ClearSessionHandoff()
        {
            if (isClearingHandoff) return;
            isClearingHandoff = true;

            try
            {
                HandoffCoachClip = null;
                HandoffTraineeClip = null;
                HandoffCoachPath = null;
                HandoffTraineePath = null;
                HandoffActiveMode = "Coach";
                HandoffTitle = "";
                HandoffAthlete = "";
                HandoffHasRecordedThisSession = false;
                HandoffCoachAutoDetected = false;
                HandoffCoachDetectionResult = null;
                HandoffTraineeAutoDetected = false;
                HandoffTraineeDetectionResult = null;
                IsReturningFromSplitScreen = false;
                if (PlayerPrefs.HasKey(PREF_KEY_RETURNING_FROM_SPLITSCREEN))
                {
                    PlayerPrefs.DeleteKey(PREF_KEY_RETURNING_FROM_SPLITSCREEN);
                }
                if (PlayerPrefs.HasKey(PREF_KEY_SPLITSCREEN_ACTIVE_TARGET))
                {
                    PlayerPrefs.DeleteKey(PREF_KEY_SPLITSCREEN_ACTIVE_TARGET);
                }
                PlayerPrefs.Save();

                if (Instance != null && !Instance.isResettingSession)
                {
                    Instance.ResetSession();
                }
            }
            finally
            {
                isClearingHandoff = false;
            }
        }

        /// <summary>
        /// Captures active motion buffers from the coach session before transitioning to split screen.
        /// </summary>
        public static void CaptureSessionHandoff()
        {
            try
            {
                // Reset handoff buffers so stale or previous session clips never persist or cross-contaminate
                HandoffCoachClip = null;
                HandoffTraineeClip = null;
                HandoffCoachPath = null;
                HandoffTraineePath = null;

                var fileMgr = MotionFileManager.Instance;
                if (fileMgr == null) fileMgr = UnityEngine.Object.FindFirstObjectByType<MotionFileManager>();
                if (fileMgr != null)
                {
                    if (fileMgr.CurrentCoachStandard != null && fileMgr.CurrentCoachStandard.HasMotionFrames(0))
                    {
                        HandoffCoachClip = fileMgr.CurrentCoachStandard;
                        HandoffCoachPath = fileMgr.LoadedCoachFilePath;
                    }
                    if (fileMgr.CurrentTraineeAttempt != null && fileMgr.CurrentTraineeAttempt.HasMotionFrames(0))
                    {
                        HandoffTraineeClip = fileMgr.CurrentTraineeAttempt;
                        HandoffTraineePath = fileMgr.LoadedTraineeFilePath;
                    }
                }

                var dashPanel = UnityEngine.Object.FindFirstObjectByType<RecordingDashboardPanel>();
                bool isCoachModeActive = dashPanel != null && dashPanel.currentTargetMode == RecordingDashboardPanel.RecordTargetMode.Coach;
                bool hasRecorded = dashPanel != null && dashPanel.HasRecordedThisSession;

                // Only adopt live recordings from ring buffer if a recording was actually made this session
                // AND only for the mode (Coach vs Trainee) that was actively being recorded!
                if (hasRecorded)
                {
                    var ringBuffer = UnityEngine.Object.FindFirstObjectByType<KinematicRingBuffer>();
                    if (ringBuffer != null)
                    {
                        var frames = ringBuffer.LastPolishedSnapshot ?? (ringBuffer.GetCurrentBuffer() as List<KinematicRingBuffer.FrameData>);
                        if (frames != null && frames.Count > 0)
                        {
                            float fps = ringBuffer.targetFPS > 0 ? ringBuffer.targetFPS : 60f;
                            var meta = new ClipMetadata
                            {
                                title = isCoachModeActive ? "Coach Live Recording" : "Trainee Live Recording",
                                athleteName = isCoachModeActive ? "Master Coach" : "Athlete",
                                isCoachStandard = isCoachModeActive,
                                fps = fps,
                                durationSeconds = (float)frames.Count / fps,
                                sensorCount = 12
                            };
                            var clip = LeSoCoClip.CreateFromBuffer(new List<KinematicRingBuffer.FrameData>(frames), meta, ringBuffer.LastRawSnapshot);
                            if (isCoachModeActive && HandoffCoachClip == null)
                            {
                                HandoffCoachClip = clip;
                            }
                            else if (!isCoachModeActive && HandoffTraineeClip == null)
                            {
                                HandoffTraineeClip = clip;
                            }
                        }
                    }
                }

                if (dashPanel != null)
                {
                    HandoffActiveMode = isCoachModeActive ? "Coach" : "Trainee";
                    if (dashPanel.titleInput != null) HandoffTitle = dashPanel.titleInput.text;
                    if (dashPanel.athleteInput != null) HandoffAthlete = dashPanel.athleteInput.text;
                    HandoffHasRecordedThisSession = hasRecorded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CoachTraineeSplitScreenController] CaptureSessionHandoff: {ex.Message}");
            }
        }

        /// <summary>
        /// Opens the Coach & Trainee split screen analysis scene, remembering the current scene for return navigation.
        /// </summary>
        public static void OpenSplitScreen()
        {
            // Preserve the user's customized Coach UI layout & panel states before unloading the Coach UI scene
            LeSoCo.UI.WorkspaceManager.CaptureCoachUISnapshot();

            CaptureSessionHandoff();

            string currentScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(currentScene) && currentScene != SPLIT_SCREEN_SCENE_NAME)
            {
                PlayerPrefs.SetString(PREF_KEY_SPLITSCREEN_PREVIOUS_SCENE, currentScene);
                PlayerPrefs.Save();
            }

            SceneManager.LoadScene(SPLIT_SCREEN_SCENE_NAME);
        }

        // Runtime Motion Buffers
        [HideInInspector] public LeSoCoClip currentCoachClip;
        [HideInInspector] public LeSoCoClip currentTraineeClip;
        [HideInInspector] public List<KinematicRingBuffer.FrameData> coachFrames = new List<KinematicRingBuffer.FrameData>();
        [HideInInspector] public List<KinematicRingBuffer.FrameData> traineeFrames = new List<KinematicRingBuffer.FrameData>();

        public List<KinematicRingBuffer.FrameData> CoachFrames => coachFrames;
        public List<KinematicRingBuffer.FrameData> TraineeFrames => traineeFrames;

        // Playback State
        [HideInInspector] public int currentFrame = 0;
        public int CurrentFrame => currentFrame;
        private float floatFrameIndex = 0f;
        [HideInInspector] public bool isPlaying = false;
        public bool IsPlaying => isPlaying;
        private float playbackSpeed = 1.0f;
        private bool isLooping = true;
        private int coachFrameOffset = 0; // Shift coach motion relative to trainee
        private bool isCamerasSynced = false;
        private int lastTogglePlayFrame = -1;
        private float lastTogglePlayTime = -1f;

        private Coroutine statusBannerRoutine;
        private Coroutine traineeThumbCoroutine;
        private Coroutine coachThumbCoroutine;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            string prev = PlayerPrefs.GetString(PREF_KEY_SPLITSCREEN_PREVIOUS_SCENE, "");
            if (!string.IsNullOrEmpty(prev)) mainSceneName = prev;
            // Clean up any legacy secondary unhide button in bottom deck
            var legacyBottomUnhide = GameObject.Find("Btn_UnhideUI_Bottom");
            if (legacyBottomUnhide != null)
            {
                if (Application.isPlaying) Destroy(legacyBottomUnhide);
                else DestroyImmediate(legacyBottomUnhide);
            }
            EnsureBackgroundClearCamera();
            autoHideUIOnPlay = PlayerPrefs.GetInt(PREF_KEY_HIDE_UI_ON_PLAY, 0) == 1;
            AutoBindReferencesIfMissing();
            EnsureEmptyPromptsExist();
            EnsureLoadingScreenExists();
            EnsureUIHidingControls();
            EnsureTutorialControls();
            EnsureResetControls();
            EnsureAvatarColliders();
            CleanupAvatarSelectionHighlights();
            EnsureSelectionHighlightUI();
            EnsureDualTimelineBars();
            EnsurePlayheadStyling();
            EnsureCameraViewControls();
            InitAthleteHeights();
            EnsureHeightControls();
            EnsureStageControls();
            EnsureFloatingErrorBanner();
            StraightenHeaderTitle();
            UpdatePromptVisibility();
            DisableKeyboardNavigationOnUI();
            RepairSplitScreenButtonIcons();

            Canvas splitCanvas = FindFirstObjectByType<Canvas>();
            if (splitCanvas != null)
            {
                ModernUITheme.ConfigureCanvasFor4K(splitCanvas, 1.0f);
            }
        }

        private void Start()
        {
            EnsureBackgroundClearCamera();
            EnsureEmptyPromptsExist();
            EnsureLoadingScreenExists();
            EnsureUIHidingControls();
            EnsureTutorialControls();
            EnsureResetControls();
            EnsureAvatarColliders();
            CleanupAvatarSelectionHighlights();
            EnsureSelectionHighlightUI();
            EnsureDualTimelineBars();
            EnsurePlayheadStyling();
            EnsureCameraViewControls();
            InitAthleteHeights();
            EnsureHeightControls();
            EnsureStageControls();
            EnsureFloatingErrorBanner();
            RepairSplitScreenButtonIcons();

            if (!string.IsNullOrEmpty(HandoffActiveMode))
            {
                lastClickedSide = (HandoffActiveMode == "Trainee") ? SplitScreenTargetSide.Trainee : SplitScreenTargetSide.Coach;
            }
            else
            {
                string savedTarget = PlayerPrefs.GetString(PREF_KEY_SPLITSCREEN_ACTIVE_TARGET, "Coach");
                lastClickedSide = (savedTarget == "Trainee") ? SplitScreenTargetSide.Trainee : SplitScreenTargetSide.Coach;
            }
            UpdateSelectionHighlightVisuals();

            StraightenHeaderTitle();
            SetupButtonListeners();
            SetupDefaultClipsIfEmpty();
            UpdateAllUI();
            UpdatePromptVisibility();
            DisableKeyboardNavigationOnUI();
            ShowStatus("Split Screen Active: Left [Trainee] | Right [Coach]. Ready to review.", Color.cyan);

            // Guarantee Split Screen Tutorial is the first thing that pops up on startup if enabled
            if (tutorialController != null && tutorialController.showOnStartup)
            {
                bool alreadyCompleted = PlayerPrefs.GetInt(CoachTraineeSplitScreenTutorialController.PREF_KEY_COMPLETED, 0) == 1;
                if (!alreadyCompleted && !tutorialController.isTutorialActive)
                {
                    tutorialController.LaunchTutorial(true);
                }
            }
        }

        public void StraightenHeaderTitle()
        {
            var titleGO = GameObject.Find("Header_Title");
            if (titleGO != null)
            {
                var tmp = titleGO.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.enableWordWrapping = false;
                    tmp.alignment = TextAlignmentOptions.MidlineLeft;
                    tmp.overflowMode = TextOverflowModes.Overflow;
                    tmp.fontSize = 12;
                    tmp.raycastTarget = false;
                }
                var rt = titleGO.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 0.5f);
                    rt.anchorMax = new Vector2(0f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.sizeDelta = new Vector2(600f, 36f);
                }

                // Place title directly beside the back button [◀ MAIN STUDIO]
                float startX = 158f;
                var backBtn = GameObject.Find("Btn_BackToMain");
                if (backBtn != null)
                {
                    var backRT = backBtn.GetComponent<RectTransform>();
                    if (backRT != null)
                    {
                        float btnWidth = backRT.rect.width > 0 ? backRT.rect.width : (backRT.sizeDelta.x > 0 ? backRT.sizeDelta.x : 130f);
                        startX = backRT.anchoredPosition.x + btnWidth + 16f;
                    }
                }

                if (titleGO.transform.parent != null)
                {
                    var parentRT = titleGO.transform.parent.GetComponent<RectTransform>();
                    if (parentRT != null && titleGO.transform.parent.name == "Center_Header")
                    {
                        parentRT.anchorMin = new Vector2(0f, 0.5f);
                        parentRT.anchorMax = new Vector2(0f, 0.5f);
                        parentRT.pivot = new Vector2(0f, 0.5f);
                        parentRT.anchoredPosition = new Vector2(startX, 0f);
                        parentRT.sizeDelta = new Vector2(600f, 36f);
                    }
                    else if (parentRT != null && titleGO.transform.parent.name == "Top_Navbar")
                    {
                        if (rt != null) rt.anchoredPosition = new Vector2(startX, 0f);
                    }

                    var parentHlg = titleGO.transform.parent.GetComponent<HorizontalLayoutGroup>();
                    if (parentHlg != null)
                    {
                        parentHlg.childControlWidth = true;
                        parentHlg.childForceExpandWidth = false;
                        parentHlg.childAlignment = TextAnchor.MiddleLeft;
                    }
                }
            }

            // Adjust Clip Title positions up slightly (from -40f to -35f) to give clearance above the load buttons
            if (coachTitleText != null)
            {
                RectTransform crt = coachTitleText.GetComponent<RectTransform>();
                if (crt != null) crt.anchoredPosition = new Vector2(12f, -35f);
            }
            if (traineeTitleText != null)
            {
                RectTransform trt = traineeTitleText.GetComponent<RectTransform>();
                if (trt != null) trt.anchoredPosition = new Vector2(12f, -35f);
            }
        }

        private void SetupButtonListeners()
        {
            // Coach Screen Button (The primary requested button!)
            if (loadCoachButton == null)
            {
                var btn = GameObject.Find("Btn_LoadCoachMotion");
                if (btn != null) loadCoachButton = btn.GetComponent<Button>();
            }
            if (loadCoachButton != null)
            {
                loadCoachButton.onClick.RemoveAllListeners();
                loadCoachButton.onClick.AddListener(OnLoadCoachButtonClicked);

                AttachOrUpdateButtonIcon(loadCoachButton.gameObject, "icon_folder", Color.white, "LOAD COACH MOTION", Color.white, 14f, 6f);
                var btnTxt = loadCoachButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
            }

            // Trainee Screen Button
            if (loadTraineeButton == null)
            {
                var btn = GameObject.Find("Btn_LoadTraineeMotion");
                if (btn != null) loadTraineeButton = btn.GetComponent<Button>();
            }
            if (loadTraineeButton != null)
            {
                loadTraineeButton.onClick.RemoveAllListeners();
                loadTraineeButton.onClick.AddListener(OnLoadTraineeButtonClicked);

                AttachOrUpdateButtonIcon(loadTraineeButton.gameObject, "icon_folder", ModernUITheme.TextAccentCyan, "LOAD TRAINEE MOTION", Color.white, 14f, 6f);
                var btnTxt = loadTraineeButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
            }

            // Playback controls
            if (playPauseButton != null)
            {
                playPauseButton.onClick.RemoveAllListeners();
                playPauseButton.onClick.AddListener(() =>
                {
                    if (UnityEngine.EventSystems.EventSystem.current != null)
                    {
                        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                    }
                    TogglePlayPause();
                });
            }
            if (jumpInButton != null)
            {
                jumpInButton.onClick.RemoveAllListeners();
                jumpInButton.onClick.AddListener(() => ScrubToFrame(0));
            }
            if (prevStageButton != null)
            {
                prevStageButton.onClick.RemoveAllListeners();
                prevStageButton.onClick.AddListener(JumpToPrevStage);
            }
            if (stepBackButton != null)
            {
                stepBackButton.onClick.RemoveAllListeners();
                stepBackButton.onClick.AddListener(() => StepFrames(-1));
            }
            if (stepForwardButton != null)
            {
                stepForwardButton.onClick.RemoveAllListeners();
                stepForwardButton.onClick.AddListener(() => StepFrames(1));
            }
            if (nextStageButton != null)
            {
                nextStageButton.onClick.RemoveAllListeners();
                nextStageButton.onClick.AddListener(JumpToNextStage);
            }
            if (jumpOutButton != null)
            {
                jumpOutButton.onClick.RemoveAllListeners();
                jumpOutButton.onClick.AddListener(() => ScrubToFrame(Mathf.Max(0, GetMaxFrames() - 1)));
            }
            if (autoDetectStagesButton != null)
            {
                autoDetectStagesButton.onClick.RemoveAllListeners();
                autoDetectStagesButton.onClick.AddListener(AutoDetectFourStages);
            }

            if (traineeTimelineBar != null)
            {
                traineeTimelineBar.BindScrubCallback(OnTraineeTimelineScrubbed);
            }
            if (coachTimelineBar != null)
            {
                coachTimelineBar.BindScrubCallback(OnCoachTimelineScrubbed);
            }

            if (timelineSlider != null && (traineeTimelineBar == null || timelineSlider != traineeTimelineBar.SliderComponent))
            {
                timelineSlider.onValueChanged.RemoveAllListeners();
                timelineSlider.onValueChanged.AddListener(OnSliderScrubbed);
            }

            if (loopToggle != null)
            {
                loopToggle.onValueChanged.RemoveAllListeners();
                loopToggle.isOn = isLooping;
                loopToggle.onValueChanged.AddListener((val) => isLooping = val);
            }

            // Speeds
            if (speedQuarterBtn != null) speedQuarterBtn.onClick.AddListener(() => SetSpeed(0.25f));
            if (speedHalfBtn != null) speedHalfBtn.onClick.AddListener(() => SetSpeed(0.5f));
            if (speedNormalBtn != null) speedNormalBtn.onClick.AddListener(() => SetSpeed(1.0f));
            if (speedDoubleBtn != null) speedDoubleBtn.onClick.AddListener(() => SetSpeed(2.0f));

            // Sync Offset
            if (offsetMinusBtn != null) offsetMinusBtn.onClick.AddListener(() => AdjustCoachOffset(-1));
            if (offsetPlusBtn != null) offsetPlusBtn.onClick.AddListener(() => AdjustCoachOffset(1));
            if (offsetResetBtn != null)
            {
                offsetResetBtn.onClick.RemoveAllListeners();
                offsetResetBtn.onClick.AddListener(ResetSession);
                var btnTxt = offsetResetBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
                var img = offsetResetBtn.GetComponent<Image>();
                if (img != null)
                {
                    img.raycastTarget = true;
                    if (offsetResetBtn.targetGraphic == null) offsetResetBtn.targetGraphic = img;
                }
            }

            // View & Session controls
            if (resetSessionButton != null)
            {
                resetSessionButton.onClick.RemoveAllListeners();
                resetSessionButton.onClick.AddListener(ResetSession);
                var btnTxt = resetSessionButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
                var img = resetSessionButton.GetComponent<Image>();
                if (img != null)
                {
                    img.raycastTarget = true;
                    if (resetSessionButton.targetGraphic == null) resetSessionButton.targetGraphic = img;
                }
            }
            if (resetButton != null && resetButton != resetSessionButton && resetButton != offsetResetBtn)
            {
                resetButton.onClick.RemoveAllListeners();
                resetButton.onClick.AddListener(ResetSession);
                var btnTxt = resetButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
                var img = resetButton.GetComponent<Image>();
                if (img != null)
                {
                    img.raycastTarget = true;
                    if (resetButton.targetGraphic == null) resetButton.targetGraphic = img;
                }
            }
            if (syncCamerasButton != null) syncCamerasButton.onClick.AddListener(ToggleSyncCameras);
            if (resetCamerasButton != null) resetCamerasButton.onClick.AddListener(ResetBothCameras);
            if (backToMainButton != null) backToMainButton.onClick.AddListener(ReturnToMainScene);
            if (tutorialButton != null)
            {
                tutorialButton.onClick.RemoveAllListeners();
                tutorialButton.onClick.AddListener(OnTutorialButtonClicked);
            }

            // UI Visibility & Immersive Mode
            if (toggleUIButton != null)
            {
                toggleUIButton.onClick.RemoveAllListeners();
                toggleUIButton.onClick.AddListener(ToggleUIVisibility);
            }
            if (floatingShowUIButton != null)
            {
                floatingShowUIButton.onClick.RemoveAllListeners();
                floatingShowUIButton.onClick.AddListener(() =>
                {
                    wasHiddenByPlay = false;
                    SetUIVisibility(true, true);
                });
            }
            if (hideUIOnPlayToggle != null)
            {
                hideUIOnPlayToggle.onValueChanged.RemoveAllListeners();
                hideUIOnPlayToggle.isOn = autoHideUIOnPlay;
                hideUIOnPlayToggle.onValueChanged.AddListener((val) =>
                {
                    autoHideUIOnPlay = val;
                    PlayerPrefs.SetInt(PREF_KEY_HIDE_UI_ON_PLAY, val ? 1 : 0);
                    PlayerPrefs.Save();
                });
            }

            DisableKeyboardNavigationOnUI();
        }

        private void Update()
        {
            if (isUserScrubbing && !Input.GetMouseButton(0))
            {
                isUserScrubbing = false;
            }

            HandleKeyboardShortcuts();
            DetectScreenClicks();

            int maxFrames = GetMaxFrames();
            if (isPlaying && maxFrames > 0)
            {
                float targetFps = 60f;
                if (currentCoachClip?.metadata != null && currentCoachClip.metadata.fps > 0)
                    targetFps = currentCoachClip.metadata.fps;
                else if (currentTraineeClip?.metadata != null && currentTraineeClip.metadata.fps > 0)
                    targetFps = currentTraineeClip.metadata.fps;

                floatFrameIndex += Time.deltaTime * targetFps * playbackSpeed;

                if (floatFrameIndex >= maxFrames)
                {
                    if (isLooping)
                    {
                        floatFrameIndex = 0f;
                    }
                    else
                    {
                        floatFrameIndex = maxFrames - 1;
                        Pause();
                    }
                }
                else if (floatFrameIndex < 0f)
                {
                    floatFrameIndex = isLooping ? maxFrames - 1 : 0f;
                }

                int newFrame = Mathf.Clamp(Mathf.FloorToInt(floatFrameIndex), 0, maxFrames - 1);
                if (newFrame != currentFrame)
                {
                    currentFrame = newFrame;
                    ApplyCurrentPoses();
                    UpdateTimelineUI();
                }
            }
        }

        private void LateUpdate()
        {
            UpdateHeadReferenceLine();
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

        private void HandleKeyboardShortcuts()
        {
            // If height input modal is open, handle enter and escape shortcuts
            if (heightInputPopup != null && heightInputPopup.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    CloseHeightPopup();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    SaveHeightFromPopup();
                    return;
                }
            }

            if (ModernUITheme.IsAnyInputFieldFocused()) return;

            // Spacebar toggles playback transport unconditionally (even during tutorial)
            if (IsSpaceBarDown())
            {
                if (UnityEngine.EventSystems.EventSystem.current != null)
                {
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                }
                TogglePlayPause();
                return;
            }

            // F1 toggles interactive tutorial
            if (Input.GetKeyDown(KeyCode.F1))
            {
                if (tutorialController != null)
                {
                    tutorialController.ToggleTutorial();
                    return;
                }
            }

            // B opens Athlete Biometrics modal (Weight, Age, Height)
            if (Input.GetKeyDown(KeyCode.B))
            {
                if (heightInputPopup != null && heightInputPopup.activeSelf)
                {
                    CloseHeightPopup();
                }
                else
                {
                    OpenHeightPopup(lastClickedSide);
                }
                return;
            }

            // R toggles Head Comparison Reference Lines
            if (Input.GetKeyDown(KeyCode.R))
            {
                ToggleHeadReferenceLine();
                return;
            }

            // If onboarding tutorial is active, delegate step navigation keys to tutorial controller
            if (tutorialController != null && tutorialController.isTutorialActive)
            {
                return;
            }

            // Global Ctrl+Q quit prompt
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.Q))
            {
                QuitConfirmationPrompt.Show();
                return;
            }

            if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.Tab))
            {
                ToggleUIVisibility();
            }
            else if (Input.GetKeyDown(KeyCode.F))
            {
                FrameActiveCamera();
            }
            else if (Input.GetKeyDown(KeyCode.PageUp) || ((Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && Input.GetKeyDown(KeyCode.LeftArrow)))
            {
                JumpToPrevStage();
            }
            else if (Input.GetKeyDown(KeyCode.PageDown) || ((Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && Input.GetKeyDown(KeyCode.RightArrow)))
            {
                JumpToNextStage();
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
                ScrubToFrame(0);
            }
            else if (Input.GetKeyDown(KeyCode.End))
            {
                ScrubToFrame(Mathf.Max(0, GetMaxFrames() - 1));
            }
            else if (Input.GetKeyDown(KeyCode.L))
            {
                if (loopToggle != null) loopToggle.isOn = !loopToggle.isOn;
                else isLooping = !isLooping;
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (isUIHidden)
                {
                    wasHiddenByPlay = false;
                    SetUIVisibility(true, true);
                }
                else
                {
                    ReturnToMainScene();
                }
            }
            else if (isUIHidden && Input.GetMouseButtonDown(0))
            {
                bool isOverUI = UnityEngine.EventSystems.EventSystem.current != null &&
                                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                if (!isOverUI)
                {
                    if (Time.unscaledTime - lastClickTime < 0.35f)
                    {
                        wasHiddenByPlay = false;
                        SetUIVisibility(true, true);
                    }
                    lastClickTime = Time.unscaledTime;
                }
            }
        }

        #region Motion Loading

        /// <summary>
        /// Called when the Coach screen button is pressed. Opens native OS file picker for .lsc motion clips.
        /// </summary>
        public void OnLoadCoachButtonClicked()
        {
            SetActiveTargetSide(SplitScreenTargetSide.Coach, false);
            string startDir = MotionSerializer.GetDefaultDirectory();
            if (!Directory.Exists(startDir))
            {
                try { Directory.CreateDirectory(startDir); } catch { }
            }
            ShowStatus("Opening file explorer for Coach motion...", Color.cyan);
            string selectedPath = FileDialogHelper.OpenFile("Select Coach Benchmark Motion (.lsc)", startDir, "lsc", "LeSoCo Clip (*.lsc)");

            if (!string.IsNullOrEmpty(selectedPath) && File.Exists(selectedPath))
            {
                LoadCoachClip(selectedPath);
            }
            else if (!string.IsNullOrEmpty(selectedPath))
            {
                ShowStatus($"Selected file not found: {Path.GetFileName(selectedPath)}", Color.red);
            }

            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
            DisableKeyboardNavigationOnUI();
        }

        /// <summary>
        /// Called when the Trainee screen button is pressed. Opens native OS file picker for .lsc motion clips.
        /// </summary>
        public void OnLoadTraineeButtonClicked()
        {
            SetActiveTargetSide(SplitScreenTargetSide.Trainee, false);
            string startDir = MotionSerializer.GetDefaultDirectory();
            if (!Directory.Exists(startDir))
            {
                try { Directory.CreateDirectory(startDir); } catch { }
            }
            ShowStatus("Opening file explorer for Trainee motion...", Color.cyan);
            string selectedPath = FileDialogHelper.OpenFile("Select Trainee Attempt Motion (.lsc)", startDir, "lsc", "LeSoCo Clip (*.lsc)");

            if (!string.IsNullOrEmpty(selectedPath) && File.Exists(selectedPath))
            {
                LoadTraineeClip(selectedPath);
            }
            else if (!string.IsNullOrEmpty(selectedPath))
            {
                ShowStatus($"Selected file not found: {Path.GetFileName(selectedPath)}", Color.red);
            }

            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
            DisableKeyboardNavigationOnUI();
        }

        public bool LoadCoachClip(string filePath)
        {
            LeSoCoClip clip = MotionSerializer.LoadClipFromFile(filePath);
            if (clip == null)
            {
                ShowStatus($"Failed to parse Coach file: {Path.GetFileName(filePath)}", Color.red);
                return false;
            }

            LeSoCoClip prevCoachClip = currentCoachClip;
            currentCoachClip = clip;
            HandoffCoachClip = clip;
            HandoffCoachPath = filePath;
            coachDetectionResult = null;
            if (ActiveClip == prevCoachClip) { ActiveDetectionResult = null; ActiveClip = null; }
            ClearCoachAutoDetectHandoff();
            coachFrames = clip.ToRuntimeFrames(useRaw: false);
            if (coachFrames == null || coachFrames.Count == 0)
            {
                coachFrames = clip.ToRuntimeFrames(useRaw: true);
            }

            if (MotionFileManager.Instance != null)
            {
                MotionFileManager.Instance.SetCurrentCoachStandard(clip);
            }

            string clipName = !string.IsNullOrEmpty(clip.metadata?.title) ? clip.metadata.title : Path.GetFileNameWithoutExtension(filePath);
            ShowStatus($"Loaded Coach Motion: {clipName} ({coachFrames.Count} frames)", ModernUITheme.TextAccentGold);

            RefreshTimelineMaxRange();
            UpdatePromptVisibility();
            ScrubToFrame(currentFrame);
            if (coachOrbitCam != null) coachOrbitCam.FrameCharacter(false);
            UpdateAllUI();
            StartSideThumbnailGeneration(isCoach: true);
            return true;
        }

        public bool LoadTraineeClip(string filePath)
        {
            LeSoCoClip clip = MotionSerializer.LoadClipFromFile(filePath);
            if (clip == null)
            {
                ShowStatus($"Failed to parse Trainee file: {Path.GetFileName(filePath)}", Color.red);
                return false;
            }

            LeSoCoClip prevTraineeClip = currentTraineeClip;
            currentTraineeClip = clip;
            HandoffTraineeClip = clip;
            HandoffTraineePath = filePath;
            traineeDetectionResult = null;
            if (ActiveClip == prevTraineeClip) { ActiveDetectionResult = null; ActiveClip = null; }
            ClearTraineeAutoDetectHandoff();
            traineeFrames = clip.ToRuntimeFrames(useRaw: false);
            if (traineeFrames == null || traineeFrames.Count == 0)
            {
                traineeFrames = clip.ToRuntimeFrames(useRaw: true);
            }

            if (MotionFileManager.Instance != null)
            {
                MotionFileManager.Instance.SetCurrentTraineeAttempt(clip);
            }

            string clipName = !string.IsNullOrEmpty(clip.metadata?.title) ? clip.metadata.title : Path.GetFileNameWithoutExtension(filePath);
            ShowStatus($"Loaded Trainee Motion: {clipName} ({traineeFrames.Count} frames)", ModernUITheme.TextAccentCyan);

            RefreshTimelineMaxRange();
            UpdatePromptVisibility();
            ScrubToFrame(currentFrame);
            if (traineeOrbitCam != null) traineeOrbitCam.FrameCharacter(false);
            UpdateAllUI();
            StartSideThumbnailGeneration(isCoach: false);
            return true;
        }

        private void SetupDefaultClipsIfEmpty()
        {
            // 1. Adopt handed-off clips from active session if present
            if (HandoffCoachClip != null && HandoffCoachClip.HasMotionFrames(0))
            {
                currentCoachClip = HandoffCoachClip;
                coachFrames = currentCoachClip.ToRuntimeFrames(useRaw: false);
            }
            else if (MotionFileManager.Instance != null && MotionFileManager.Instance.CurrentCoachStandard != null && MotionFileManager.Instance.CurrentCoachStandard.HasMotionFrames(0))
            {
                currentCoachClip = MotionFileManager.Instance.CurrentCoachStandard;
                coachFrames = currentCoachClip.ToRuntimeFrames(useRaw: false);
            }
            else
            {
                currentCoachClip = null;
                if (coachFrames != null) coachFrames.Clear();
            }

            if (HandoffTraineeClip != null && HandoffTraineeClip.HasMotionFrames(0))
            {
                currentTraineeClip = HandoffTraineeClip;
                traineeFrames = currentTraineeClip.ToRuntimeFrames(useRaw: false);
            }
            else if (MotionFileManager.Instance != null && MotionFileManager.Instance.CurrentTraineeAttempt != null && MotionFileManager.Instance.CurrentTraineeAttempt.HasMotionFrames(0))
            {
                currentTraineeClip = MotionFileManager.Instance.CurrentTraineeAttempt;
                traineeFrames = currentTraineeClip.ToRuntimeFrames(useRaw: false);
            }
            else
            {
                currentTraineeClip = null;
                if (traineeFrames != null) traineeFrames.Clear();
            }

            // Safety guard: If Coach and Trainee ended up with the exact same clip reference,
            // check which role it actually belongs to so we don't duplicate it across viewports
            if (currentCoachClip != null && currentTraineeClip != null && ReferenceEquals(currentCoachClip, currentTraineeClip))
            {
                if (HandoffActiveMode == "Trainee" || (currentTraineeClip.metadata != null && !currentTraineeClip.metadata.isCoachStandard))
                {
                    currentCoachClip = null;
                    if (coachFrames != null) coachFrames.Clear();
                }
                else
                {
                    currentTraineeClip = null;
                    if (traineeFrames != null) traineeFrames.Clear();
                }
            }

            // 3. If no motion is loaded, remain in empty state and display warning prompts
            EnsureEmptyPromptsExist();
            UpdatePromptVisibility();
            RefreshTimelineMaxRange();
            RestoreAutoDetectResultsFromHandoff();
            ScrubToFrame(0);
            if (coachFrames != null && coachFrames.Count > 0) StartSideThumbnailGeneration(isCoach: true);
            if (traineeFrames != null && traineeFrames.Count > 0) StartSideThumbnailGeneration(isCoach: false);
        }

        private static bool ClipsMatchIdentity(LeSoCoClip a, LeSoCoClip b)
        {
            if (a == null || b == null) return false;
            if (ReferenceEquals(a, b)) return true;
            string titleA = a.metadata?.title ?? "";
            string titleB = b.metadata?.title ?? "";
            int framesA = (a.metadata != null && a.metadata.frameCount > 0) ? a.metadata.frameCount : a.frameCount;
            int framesB = (b.metadata != null && b.metadata.frameCount > 0) ? b.metadata.frameCount : b.frameCount;
            return framesA > 0 && framesA == framesB && string.Equals(titleA, titleB, StringComparison.Ordinal);
        }

        private void RestoreAutoDetectResultsFromHandoff()
        {
            if (HandoffCoachAutoDetected && HandoffCoachDetectionResult != null && HandoffCoachDetectionResult.success &&
                currentCoachClip != null && (HandoffCoachClip == null || ClipsMatchIdentity(currentCoachClip, HandoffCoachClip)))
            {
                coachDetectionResult = HandoffCoachDetectionResult;
                HandoffCoachClip = currentCoachClip;
            }
            else
            {
                coachDetectionResult = null;
                if (HandoffCoachAutoDetected) ClearCoachAutoDetectHandoff();
            }

            if (HandoffTraineeAutoDetected && HandoffTraineeDetectionResult != null && HandoffTraineeDetectionResult.success &&
                currentTraineeClip != null && (HandoffTraineeClip == null || ClipsMatchIdentity(currentTraineeClip, HandoffTraineeClip)))
            {
                traineeDetectionResult = HandoffTraineeDetectionResult;
                HandoffTraineeClip = currentTraineeClip;
            }
            else
            {
                traineeDetectionResult = null;
                if (HandoffTraineeAutoDetected) ClearTraineeAutoDetectHandoff();
            }

            if (lastClickedSide == SplitScreenTargetSide.Coach && hasDetectedCoachStages)
            {
                ActiveDetectionResult = coachDetectionResult;
                ActiveClip = currentCoachClip;
            }
            else if (lastClickedSide == SplitScreenTargetSide.Trainee && hasDetectedTraineeStages)
            {
                ActiveDetectionResult = traineeDetectionResult;
                ActiveClip = currentTraineeClip;
            }
            else if (hasDetectedCoachStages)
            {
                ActiveDetectionResult = coachDetectionResult;
                ActiveClip = currentCoachClip;
            }
            else if (hasDetectedTraineeStages)
            {
                ActiveDetectionResult = traineeDetectionResult;
                ActiveClip = currentTraineeClip;
            }
            else
            {
                ActiveDetectionResult = null;
                ActiveClip = null;
            }

            if (hasUserAutoDetectedStages) UpdateTimelineStageHighlights();
            else ClearTimelineStageHighlights();
        }

        /// <summary>
        /// Guarantees a dedicated full-screen camera exists at depth -10 with cullingMask = 0 and SolidColor clearing.
        /// This completely purges stale GPU framebuffers and prevents previous scenes (like Coach Studio) from ghosting behind transparent viewports.
        /// </summary>
        public void EnsureBackgroundClearCamera()
        {
            if (backgroundClearCamera == null)
            {
                var existingGO = GameObject.Find("Background_Clear_Camera");
                if (existingGO != null)
                {
                    backgroundClearCamera = existingGO.GetComponent<Camera>();
                }
            }

            if (backgroundClearCamera == null)
            {
                GameObject camGO = new GameObject("Background_Clear_Camera");
                camGO.transform.position = Vector3.zero;
                camGO.transform.rotation = Quaternion.identity;

                backgroundClearCamera = camGO.AddComponent<Camera>();
            }

            if (backgroundClearCamera != null)
            {
                backgroundClearCamera.tag = "Untagged";
                backgroundClearCamera.clearFlags = CameraClearFlags.SolidColor;
                backgroundClearCamera.backgroundColor = ModernUITheme.ResolveDarkest;
                backgroundClearCamera.cullingMask = 0; // Render nothing, purely clear the full screen buffer
                backgroundClearCamera.depth = -10f;    // Render first before split viewports
                backgroundClearCamera.rect = new Rect(0f, 0f, 1f, 1f);
                backgroundClearCamera.nearClipPlane = 0.1f;
                backgroundClearCamera.farClipPlane = 1f;

                // Strip accidental AudioListeners to avoid duplicate listener warnings
                var listener = backgroundClearCamera.GetComponent<AudioListener>();
                if (listener != null)
                {
                    if (Application.isPlaying) Destroy(listener);
                    else DestroyImmediate(listener);
                }

                // Configure URP UniversalAdditionalCameraData if URP is active
                var urpCamType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (urpCamType != null)
                {
                    var urpData = backgroundClearCamera.GetComponent(urpCamType) ?? backgroundClearCamera.gameObject.AddComponent(urpCamType);
                    if (urpData != null)
                    {
                        try
                        {
                            var renderShadowsProp = urpCamType.GetProperty("renderShadows");
                            if (renderShadowsProp != null && renderShadowsProp.CanWrite)
                                renderShadowsProp.SetValue(urpData, false, null);

                            var renderPostProp = urpCamType.GetProperty("renderPostProcessing");
                            if (renderPostProp != null && renderPostProp.CanWrite)
                                renderPostProp.SetValue(urpData, false, null);
                        }
                        catch (Exception) { }
                    }
                }
            }

            // Ensure distinct rendering depths and valid split-screen viewport rects between trainee and coach cameras
            if (traineeCamera != null)
            {
                traineeCamera.depth = 0f;
                traineeCamera.rect = new Rect(0f, 0f, 0.5f, 1f);
                if (traineeOrbitCam != null) traineeOrbitCam.viewportRect = new Rect(0f, 0f, 0.5f, 1f);
            }
            if (coachCamera != null)
            {
                coachCamera.depth = 1f;
                coachCamera.rect = new Rect(0.5f, 0f, 0.5f, 1f);
                if (coachOrbitCam != null) coachOrbitCam.viewportRect = new Rect(0.5f, 0f, 0.5f, 1f);
            }
        }

        public void EnsureEmptyPromptsExist()
        {
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            // Trainee Empty State Prompt
            if (traineePrompt == null)
            {
                Transform parent = canvas.transform.Find("Trainee_Screen_HUD") ?? canvas.transform;
                Transform existing = parent.Find("Placeholder_Prompt_Trainee");
                if (existing != null)
                {
                    traineePrompt = existing.gameObject;
                    CleanPromptButtons(existing, "Btn_PromptLoadTrainee", "LOAD TRAINEE MOTION");
                }
                else
                {
                    GameObject pGO = new GameObject("Placeholder_Prompt_Trainee", typeof(RectTransform));
                    pGO.transform.SetParent(parent, false);
                    RectTransform pr = pGO.GetComponent<RectTransform>();
                    pr.anchorMin = new Vector2(0.08f, 0.25f);
                    pr.anchorMax = new Vector2(0.92f, 0.75f);
                    pr.offsetMin = pr.offsetMax = Vector2.zero;

                    GameObject tGO = new GameObject("Prompt_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tGO.transform.SetParent(pGO.transform, false);
                    RectTransform tr = tGO.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero;
                    tr.anchorMax = Vector2.one;
                    tr.offsetMin = tr.offsetMax = Vector2.zero;
                    var tmp = tGO.GetComponent<TextMeshProUGUI>();
                    tmp.text = "No .LSC Motion Clip Loaded\n\nClick 'LOAD TRAINEE MOTION' to load recorded kinematics.\n\n(Exclusively supports LeSoCo .lsc format)";
                    tmp.fontSize = 15;
                    tmp.color = ModernUITheme.TextSecondary;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.raycastTarget = false;

                    traineePrompt = pGO;
                }
            }
            else
            {
                CleanPromptButtons(traineePrompt.transform, "Btn_PromptLoadTrainee", "LOAD TRAINEE MOTION");
            }
            if (traineePrompt != null)
            {
                var existingTmp = traineePrompt.GetComponentInChildren<TextMeshProUGUI>();
                if (existingTmp != null) existingTmp.raycastTarget = false;
            }

            // Coach Empty State Prompt
            if (coachPrompt == null)
            {
                Transform parent = canvas.transform.Find("Coach_Screen_HUD") ?? canvas.transform;
                Transform existing = parent.Find("Placeholder_Prompt_Coach");
                if (existing != null)
                {
                    coachPrompt = existing.gameObject;
                    CleanPromptButtons(existing, "Btn_PromptLoadCoach", "LOAD COACH MOTION");
                }
                else
                {
                    GameObject pGO = new GameObject("Placeholder_Prompt_Coach", typeof(RectTransform));
                    pGO.transform.SetParent(parent, false);
                    RectTransform pr = pGO.GetComponent<RectTransform>();
                    pr.anchorMin = new Vector2(0.08f, 0.25f);
                    pr.anchorMax = new Vector2(0.92f, 0.75f);
                    pr.offsetMin = pr.offsetMax = Vector2.zero;

                    GameObject tGO = new GameObject("Prompt_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tGO.transform.SetParent(pGO.transform, false);
                    RectTransform tr = tGO.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero;
                    tr.anchorMax = Vector2.one;
                    tr.offsetMin = tr.offsetMax = Vector2.zero;
                    var tmp = tGO.GetComponent<TextMeshProUGUI>();
                    tmp.text = "No .LSC Motion Clip Loaded\n\nClick 'LOAD COACH MOTION' to load recorded kinematics.\n\n(Exclusively supports LeSoCo .lsc format)";
                    tmp.fontSize = 15;
                    tmp.color = ModernUITheme.TextSecondary;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.raycastTarget = false;

                    coachPrompt = pGO;
                }
            }
            else
            {
                CleanPromptButtons(coachPrompt.transform, "Btn_PromptLoadCoach", "LOAD COACH MOTION");
            }
            if (coachPrompt != null)
            {
                var existingTmp = coachPrompt.GetComponentInChildren<TextMeshProUGUI>();
                if (existingTmp != null) existingTmp.raycastTarget = false;
            }
        }

        private void CleanPromptButtons(Transform promptT, string btnName, string buttonLabel)
        {
            if (promptT == null) return;
            Transform btn = promptT.Find(btnName);
            if (btn != null)
            {
                if (Application.isPlaying) Destroy(btn.gameObject);
                else DestroyImmediate(btn.gameObject);
            }
            Transform txt = promptT.Find("Prompt_Text");
            if (txt != null)
            {
                RectTransform tr = txt.GetComponent<RectTransform>();
                if (tr != null)
                {
                    tr.anchorMin = Vector2.zero;
                    tr.anchorMax = Vector2.one;
                    tr.offsetMin = tr.offsetMax = Vector2.zero;
                }
                var tmp = txt.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.text = $"No .LSC Motion Clip Loaded\n\nClick '{buttonLabel}' to load recorded kinematics.\n\n(Exclusively supports LeSoCo .lsc format)";
                }
            }
        }

        public void UpdatePromptVisibility()
        {
            bool hasCoach = coachFrames != null && coachFrames.Count > 0;
            bool hasTrainee = traineeFrames != null && traineeFrames.Count > 0;

            if (coachPrompt != null) coachPrompt.SetActive(!isUIHidden && !hasCoach);
            if (traineePrompt != null) traineePrompt.SetActive(!isUIHidden && !hasTrainee);

            // Hide character models until motion is imported for their respective screens
            SetAvatarVisibility(true, hasCoach);
            SetAvatarVisibility(false, hasTrainee);

            if (!hasCoach)
            {
                if (coachTitleText != null) coachTitleText.text = "<b>COACH:</b> <color=#94A3B8>No Motion Loaded</color>";
                if (coachAthleteText != null) coachAthleteText.text = "Status: <color=#FBBF24>Awaiting .lsc file</color>";
                if (coachFramesText != null) coachFramesText.text = "Frame 0/0";
                ResetAvatarPose(coachAnimator);
            }

            if (!hasTrainee)
            {
                if (traineeTitleText != null) traineeTitleText.text = "<b>TRAINEE:</b> <color=#94A3B8>No Motion Loaded</color>";
                if (traineeAthleteText != null) traineeAthleteText.text = "Status: <color=#38BDF8>Awaiting .lsc file</color>";
                if (traineeFramesText != null) traineeFramesText.text = "Frame 0/0";
                ResetAvatarPose(traineeAnimator);
            }

            bool hasAny = hasCoach || hasTrainee;
            if (timelineSlider != null) timelineSlider.interactable = hasAny;
            UpdateSelectionHighlightVisuals();
            UpdateHeadReferenceLine();
        }

        public void EnsureHumanoidAvatar(Animator anim)
        {
            if (anim == null) return;

            // Detect if this Animator belongs to the Soccer_Player / HD Neutral M character hierarchy
            // (which has CC_Base_BoneRoot directly under the root and no CC4_Dummy_muscle child).
            bool isSoccerPlayerHierarchy = anim.transform.Find("CC_Base_BoneRoot") != null &&
                                           anim.transform.Find("CC4_Dummy_muscle") == null;

            // If a CC4_Dummy_muscle Avatar or Controller was mistakenly assigned to a Soccer_Player instance,
            // Mecanim cannot bind the HD Neutral M bone hierarchy properly.
            if (isSoccerPlayerHierarchy)
            {
                if (anim.runtimeAnimatorController != null &&
                    anim.runtimeAnimatorController.name.IndexOf("CC4_Dummy", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    anim.runtimeAnimatorController = null;
                }

                if (anim.avatar != null &&
                    anim.avatar.name.IndexOf("CC4_Dummy", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    anim.avatar = null;
                }
            }

            if (anim.avatar != null && anim.avatar.isHuman) return;

            // If humanoidAvatarAsset is valid and compatible with this hierarchy, assign it
            if (humanoidAvatarAsset != null && humanoidAvatarAsset.isHuman)
            {
                bool assetIsDummy = humanoidAvatarAsset.name.IndexOf("CC4_Dummy", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isSoccerPlayerHierarchy || !assetIsDummy)
                {
                    anim.avatar = humanoidAvatarAsset;
                    return;
                }
            }

            // Runtime & Editor lookup 1: Load native Avatar from Resources/Soccer_Player prefab
            var soccerPrefab = Resources.Load<GameObject>("Soccer_Player");
            if (soccerPrefab != null)
            {
                var prefabAnim = soccerPrefab.GetComponent<Animator>();
                if (prefabAnim != null && prefabAnim.avatar != null && prefabAnim.avatar.isHuman)
                {
                    humanoidAvatarAsset = prefabAnim.avatar;
                    anim.avatar = humanoidAvatarAsset;
                    return;
                }
            }

#if UNITY_EDITOR
            // Editor lookup 2: Load directly from project FBX assets (prioritize HD Neutral M for Soccer_Player)
            string primaryFbx = isSoccerPlayerHierarchy
                ? "Assets/RehabSnapshots/SG_SoCo/HD Neutral M.fbx"
                : "Assets/CC4_Characters/CC4_DummyM_poses/CC4_Dummy_muscle.Fbx";
            string secondaryFbx = isSoccerPlayerHierarchy
                ? "Assets/CC4_Characters/CC4_DummyM_poses/CC4_Dummy_muscle.Fbx"
                : "Assets/RehabSnapshots/SG_SoCo/HD Neutral M.fbx";

            var primaryAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(primaryFbx);
            if (primaryAssets != null)
            {
                for (int i = 0; i < primaryAssets.Length; i++)
                {
                    if (primaryAssets[i] is Avatar av && av.isHuman)
                    {
                        humanoidAvatarAsset = av;
                        anim.avatar = av;
                        return;
                    }
                }
            }

            var secondaryAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(secondaryFbx);
            if (secondaryAssets != null)
            {
                for (int i = 0; i < secondaryAssets.Length; i++)
                {
                    if (secondaryAssets[i] is Avatar av && av.isHuman)
                    {
                        humanoidAvatarAsset = av;
                        anim.avatar = av;
                        return;
                    }
                }
            }
#endif

            // Fallback 3: check other animators in the scene (including inactive)
            var anims = Resources.FindObjectsOfTypeAll<Animator>();
            for (int i = 0; i < anims.Length; i++)
            {
                if (anims[i] != null && anims[i].avatar != null && anims[i].avatar.isHuman)
                {
                    bool candidateIsDummy = anims[i].avatar.name.IndexOf("CC4_Dummy", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isSoccerPlayerHierarchy || !candidateIsDummy)
                    {
                        humanoidAvatarAsset = anims[i].avatar;
                        anim.avatar = humanoidAvatarAsset;
                        return;
                    }
                }
            }
        }

        public const int TraineeStudioLayer = SplitScreenOrbitCamera.TraineeStudioLayer;
        public const int CoachStudioLayer = SplitScreenOrbitCamera.CoachStudioLayer;

        public static int GetStudioLayer(bool isCoach)
        {
            return isCoach ? CoachStudioLayer : TraineeStudioLayer;
        }

        public static int GetCameraCullingMask(bool isCoach)
        {
            int oppositeLayer = isCoach ? TraineeStudioLayer : CoachStudioLayer;
            return ~(1 << oppositeLayer);
        }

        public static void SetLayerRecursively(GameObject root, int layer)
        {
            if (root == null) return;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null)
                {
                    transforms[i].gameObject.layer = layer;
                }
            }
        }

        public void EnsureStudioIsolation()
        {
            GameObject traineeStudio = GameObject.Find("Trainee_Studio");
            if (traineeStudio != null)
            {
                SetLayerRecursively(traineeStudio, TraineeStudioLayer);
            }
            if (traineeAvatarRoot != null)
            {
                SetLayerRecursively(traineeAvatarRoot, TraineeStudioLayer);
            }

            GameObject coachStudio = GameObject.Find("Coach_Studio");
            if (coachStudio != null)
            {
                SetLayerRecursively(coachStudio, CoachStudioLayer);
            }
            if (coachAvatarRoot != null)
            {
                SetLayerRecursively(coachAvatarRoot, CoachStudioLayer);
            }

            if (traineeCamera != null)
            {
                traineeCamera.cullingMask = GetCameraCullingMask(isCoach: false);
            }
            if (coachCamera != null)
            {
                coachCamera.cullingMask = GetCameraCullingMask(isCoach: true);
            }
        }

        private bool hasValidatedCoachAvatar = false;
        private bool hasValidatedTraineeAvatar = false;

        /// <summary>
        /// Self-heals or replaces broken scene avatar instances from Resources/Soccer_Player at runtime,
        /// and ensures the studio directional light, floor turf material, and transparent HUD container are properly configured.
        /// </summary>
        public void EnsureValidAvatarInstance(bool isCoach)
        {
            string studioName = isCoach ? "Coach_Studio" : "Trainee_Studio";
            string avatarName = isCoach ? "Coach_Avatar" : "Trainee_Avatar";
            string floorName = isCoach ? "Coach_Floor" : "Trainee_Floor";
            string lightName = isCoach ? "Coach_DirectionalLight" : "Trainee_DirectionalLight";
            Vector3 studioWorldPos = isCoach ? new Vector3(20f, 0f, 0f) : new Vector3(-20f, 0f, 0f);
            int studioLayer = GetStudioLayer(isCoach);

            GameObject root = isCoach
                ? FindAvatarRoot(ref coachAvatarRoot, coachAnimator, studioName, avatarName)
                : FindAvatarRoot(ref traineeAvatarRoot, traineeAnimator, studioName, avatarName);
            Animator anim = isCoach ? coachAnimator : traineeAnimator;
            if (anim == null && root != null)
            {
                anim = root.GetComponent<Animator>() ?? root.GetComponentInChildren<Animator>();
            }

            // Locate studio container if present in scene
            GameObject studio = GameObject.Find(studioName);
            if (studio == null && root != null && root.transform.parent != null && root.transform.parent.name == studioName)
            {
                studio = root.transform.parent.gameObject;
            }

            // Ensure studio lighting and floor material are active and valid when a studio exists
            if (studio != null)
            {
                studio.transform.position = studioWorldPos;

                // Ensure directional light is present and enabled
                Light studioLight = studio.GetComponentInChildren<Light>(true);
                if (studioLight == null)
                {
                    GameObject lightGO = new GameObject(lightName, typeof(Light));
                    lightGO.transform.SetParent(studio.transform, false);
                    studioLight = lightGO.GetComponent<Light>();
                    studioLight.type = LightType.Directional;
                    studioLight.color = isCoach ? new Color(1.0f, 0.96f, 0.90f) : new Color(0.95f, 0.97f, 1.0f);
                    studioLight.intensity = 1.15f;
                    lightGO.transform.rotation = Quaternion.Euler(50f, isCoach ? -30f : 30f, 0f);
                }
                else if (!studioLight.gameObject.activeSelf || !studioLight.enabled)
                {
                    studioLight.gameObject.SetActive(true);
                    studioLight.enabled = true;
                }
                if (studioLight != null)
                {
                    studioLight.cullingMask = GetCameraCullingMask(isCoach);
                }

                // Ensure studio floor has a valid URP/Standard material
                Transform floorT = studio.transform.Find(floorName);
                if (floorT != null)
                {
                    floorT.gameObject.layer = studioLayer;
                    var floorRend = floorT.GetComponent<Renderer>();
                    if (floorRend != null && (floorRend.sharedMaterial == null || floorRend.sharedMaterial.shader == null || floorRend.sharedMaterial.shader.name == "Hidden/InternalErrorShader"))
                    {
                        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        if (litShader != null)
                        {
                            Material mat = new Material(litShader);
                            mat.color = isCoach ? new Color(0.12f, 0.10f, 0.08f) : new Color(0.08f, 0.11f, 0.14f);
                            floorRend.sharedMaterial = mat;
                        }
                    }
                }

                SetLayerRecursively(studio, studioLayer);

                // Ensure HUD containers do not have opaque background images blocking the 3D camera viewports
                GameObject hudGO = isCoach ? coachHUD : traineeHUD;
                if (hudGO != null)
                {
                    var hudImg = hudGO.GetComponent<Image>();
                    if (hudImg != null && hudImg.color.a > 0.01f)
                    {
                        hudImg.color = Color.clear;
                        hudImg.raycastTarget = false;
                    }
                }
            }

            // Determine if this is the scene's Soccer_Player character (has CC_Base_BoneRoot) or if it is missing inside an active studio
            bool isSceneSoccerPlayer = root != null && root.transform.Find("CC_Base_BoneRoot") != null;
            bool alreadyValidated = isCoach ? hasValidatedCoachAvatar : hasValidatedTraineeAvatar;

            if (isSceneSoccerPlayer || (root == null && studio != null))
            {
                bool needsFreshInstantiate = false;
                if (root == null || anim == null)
                {
                    needsFreshInstantiate = true;
                }
                else if (Application.isPlaying && !alreadyValidated)
                {
                    // In Play Mode, always replace the serialized scene avatar once with a clean Resources/Soccer_Player
                    // instance so Mecanim human bone bindings are guaranteed 100% fresh even if the scene had overridden m_Avatar.
                    needsFreshInstantiate = true;
                }
                else if (anim.avatar == null || !anim.avatar.isHuman ||
                         anim.avatar.name.IndexOf("CC4_Dummy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         anim.runtimeAnimatorController != null)
                {
                    needsFreshInstantiate = true;
                }
                else
                {
                    Transform hipsCheck = anim.GetBoneTransform(HumanBodyBones.Hips);
                    Transform headCheck = anim.GetBoneTransform(HumanBodyBones.Head);
                    if (hipsCheck == null || headCheck == null)
                    {
                        needsFreshInstantiate = true;
                    }
                }

                if (needsFreshInstantiate)
                {
                    GameObject playerPrefab = Resources.Load<GameObject>("Soccer_Player");
                    if (playerPrefab != null)
                    {
                        Transform parentT = studio != null ? studio.transform : (root != null ? root.transform.parent : null);
                        bool wasActive = root != null && root.activeSelf;

                        if (root != null)
                        {
                            root.name = avatarName + "_Deprecated";
                            root.SetActive(false);
                            if (Application.isPlaying) Destroy(root);
                            else DestroyImmediate(root);
                        }

                        GameObject newAvatar = Instantiate(playerPrefab, parentT);
                        newAvatar.name = avatarName;
                        if (parentT != null)
                        {
                            newAvatar.transform.localPosition = Vector3.zero;
                            newAvatar.transform.localRotation = Quaternion.identity;
                        }
                        else
                        {
                            newAvatar.transform.position = studioWorldPos;
                            newAvatar.transform.rotation = Quaternion.identity;
                        }
                        newAvatar.transform.localScale = Vector3.one;
                        SetLayerRecursively(newAvatar, studioLayer);

                        Animator newAnim = newAvatar.GetComponent<Animator>() ?? newAvatar.GetComponentInChildren<Animator>();
                        if (newAnim != null)
                        {
                            newAnim.runtimeAnimatorController = null;
                            newAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                            EnsureHumanoidAvatar(newAnim);
                        }

                        root = newAvatar;
                        anim = newAnim;

                        if (isCoach)
                        {
                            coachAvatarRoot = newAvatar;
                            coachAnimator = newAnim;
                            hasValidatedCoachAvatar = true;
                            if (coachOrbitCam != null) coachOrbitCam.SetTarget(newAvatar.transform);
                        }
                        else
                        {
                            traineeAvatarRoot = newAvatar;
                            traineeAnimator = newAnim;
                            hasValidatedTraineeAvatar = true;
                            if (traineeOrbitCam != null) traineeOrbitCam.SetTarget(newAvatar.transform);
                        }

                        newAvatar.SetActive(wasActive);
                        EnsureAvatarColliders();
                    }
                }
                else
                {
                    if (root != null) SetLayerRecursively(root, studioLayer);
                    if (isCoach) hasValidatedCoachAvatar = true;
                    else hasValidatedTraineeAvatar = true;
                }
            }
            else if (root != null)
            {
                SetLayerRecursively(root, studioLayer);
            }
        }

        public void SetAvatarVisibility(bool isCoach, bool visible)
        {
            if (visible)
            {
                EnsureValidAvatarInstance(isCoach);
            }

            int studioLayer = GetStudioLayer(isCoach);

            GameObject root = isCoach
                ? FindAvatarRoot(ref coachAvatarRoot, coachAnimator, "Coach_Studio", "Coach_Avatar")
                : FindAvatarRoot(ref traineeAvatarRoot, traineeAnimator, "Trainee_Studio", "Trainee_Avatar");

            Animator anim = isCoach ? coachAnimator : traineeAnimator;
            if (anim == null && root != null)
            {
                anim = root.GetComponent<Animator>() ?? root.GetComponentInChildren<Animator>();
                if (isCoach) coachAnimator = anim;
                else traineeAnimator = anim;
            }

            if (root != null)
            {
                bool wasActive = root.activeSelf;
                if (wasActive != visible)
                {
                    root.SetActive(visible);
                }

                // Assign root and all child objects/renderers to their isolated studio layer so the opposite camera cannot see them
                SetLayerRecursively(root, studioLayer);
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        renderers[i].gameObject.layer = studioLayer;
                        if (renderers[i].enabled != visible)
                        {
                            renderers[i].enabled = visible;
                        }
                        if (visible && renderers[i] is SkinnedMeshRenderer smr)
                        {
                            smr.updateWhenOffscreen = true;
                        }
                    }
                }

                if (visible)
                {
                    if (root.transform.parent != null)
                    {
                        root.transform.localPosition = Vector3.zero;
                        root.transform.localRotation = Quaternion.identity;
                    }
                    else
                    {
                        root.transform.position = isCoach ? new Vector3(20f, 0f, 0f) : new Vector3(-20f, 0f, 0f);
                        root.transform.rotation = Quaternion.identity;
                    }

                    if (anim != null)
                    {
                        EnsureHumanoidAvatar(anim);
                        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        if (anim.enabled) anim.enabled = false;
                    }

                    float heightCm = isCoach ? coachHeightCm : traineeHeightCm;
                    ApplyAvatarScale(root, anim, heightCm);

                    var orbitCam = isCoach ? coachOrbitCam : traineeOrbitCam;
                    if (orbitCam != null)
                    {
                        if (orbitCam.target != root.transform)
                        {
                            orbitCam.SetTarget(root.transform);
                        }
                        if (!wasActive)
                        {
                            orbitCam.FrameCharacter(false);
                        }
                    }
                }
            }
            else
            {
                if (anim != null && anim.gameObject.activeSelf != visible)
                {
                    anim.gameObject.SetActive(visible);
                }
            }
        }

        private GameObject FindAvatarRoot(ref GameObject cachedRoot, Animator anim, string studioName, string avatarName)
        {
            if (cachedRoot != null) return cachedRoot;

            if (anim != null)
            {
                Transform t = anim.transform;
                while (t != null)
                {
                    if (t.name == avatarName)
                    {
                        cachedRoot = t.gameObject;
                        return cachedRoot;
                    }
                    t = t.parent;
                }
                cachedRoot = anim.gameObject;
                return cachedRoot;
            }

            GameObject studio = GameObject.Find(studioName);
            if (studio == null)
            {
                var studios = Resources.FindObjectsOfTypeAll<GameObject>();
                for (int i = 0; i < studios.Length; i++)
                {
                    if (studios[i] != null && studios[i].name == studioName && studios[i].transform.parent == null)
                    {
                        studio = studios[i];
                        break;
                    }
                }
            }

            if (studio != null)
            {
                Transform avT = studio.transform.Find(avatarName);
                if (avT != null)
                {
                    cachedRoot = avT.gameObject;
                    return cachedRoot;
                }
            }

            var allGOs = Resources.FindObjectsOfTypeAll<GameObject>();
            for (int i = 0; i < allGOs.Length; i++)
            {
                if (allGOs[i] != null && allGOs[i].name == avatarName)
                {
                    cachedRoot = allGOs[i];
                    return cachedRoot;
                }
            }

            return null;
        }

        private void ResetAvatarPose(Animator anim)
        {
            if (anim == null) return;
            EnsureHumanoidAvatar(anim);
            bool wasActive = anim.gameObject.activeSelf;
            if (!wasActive) anim.gameObject.SetActive(true);
            anim.enabled = true;
            anim.Rebind();
            anim.Update(0f);
            anim.enabled = false;
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips != null)
            {
                // In CC4 / Soccer_Player (HD Neutral M), CC_Base_Hip's parent (CC_Base_BoneRoot) has a -90 deg X rotation,
                // so local Z is World Up (+Y) and the rest rotation of CC_Base_Hip is (90, 0, 0).
                bool parentIsZUp = hips.parent != null && Mathf.Abs(Vector3.Dot(hips.parent.up, Vector3.forward)) > 0.8f;
                if (parentIsZUp)
                {
                    hips.localPosition = new Vector3(0f, 0f, 0.96356f);
                    hips.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
                else
                {
                    hips.localPosition = new Vector3(0f, 0.95f, 0f);
                    hips.localRotation = Quaternion.identity;
                }
            }
            if (!wasActive) anim.gameObject.SetActive(false);
        }

        private LeSoCoClip GenerateDemoClip(string title, string athlete, bool isCoach, float motionScale)
        {
            int count = 90;
            float fps = 60f;
            List<KinematicRingBuffer.FrameData> frames = new List<KinematicRingBuffer.FrameData>(count);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                float kickSwing = Mathf.Sin(t * Mathf.PI * 2f) * motionScale;

                var f = new KinematicRingBuffer.FrameData();
                f.timeStamp = (float)i / fps;
                f.hipPosition = new Vector3(0, 0.95f + (Mathf.Sin(t * Mathf.PI * 4f) * 0.04f * motionScale), 0);
                f.rightKneePos = f.hipPosition + new Vector3(0.12f, -0.42f, kickSwing * 0.35f);
                f.rightFootPos = f.rightKneePos + new Vector3(0.04f, -0.42f, kickSwing * 0.50f);
                f.leftKneePos = f.hipPosition + new Vector3(-0.12f, -0.44f, -kickSwing * 0.12f);
                f.leftFootPos = f.leftKneePos + new Vector3(-0.02f, -0.44f, -kickSwing * 0.15f);

                f.boneRotations[HumanBodyBones.Hips] = Quaternion.Euler(0, kickSwing * 12f, 0);
                f.boneRotations[HumanBodyBones.Spine] = Quaternion.Euler(8f * motionScale, 0f, 0f);
                f.boneRotations[HumanBodyBones.RightUpperLeg] = Quaternion.Euler(-kickSwing * 65f, 0f, 0f);
                f.boneRotations[HumanBodyBones.RightLowerLeg] = Quaternion.Euler(Mathf.Max(0, kickSwing * 85f), 0f, 0f);
                f.boneRotations[HumanBodyBones.LeftUpperLeg] = Quaternion.Euler(kickSwing * 22f, 0f, 0f);
                f.boneRotations[HumanBodyBones.LeftLowerLeg] = Quaternion.Euler(Mathf.Max(0, -kickSwing * 25f), 0f, 0f);
                f.boneRotations[HumanBodyBones.RightUpperArm] = Quaternion.Euler(-kickSwing * 35f, 0f, 15f);
                f.boneRotations[HumanBodyBones.LeftUpperArm] = Quaternion.Euler(kickSwing * 35f, 0f, -15f);

                frames.Add(f);
            }

            ClipMetadata meta = new ClipMetadata
            {
                title = title,
                athleteName = athlete,
                isCoachStandard = isCoach,
                fps = fps,
                durationSeconds = (float)count / fps,
                frameCount = count,
                sensorMode = "mocopi_12_sensor",
                dateRecorded = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                polishNotes = "Procedural Demonstration Motion"
            };

            return LeSoCoClip.CreateFromBuffer(frames, meta);
        }

        #endregion

        #region Posing & Playback

        public int GetMaxFrames()
        {
            int c = coachFrames != null ? coachFrames.Count : 0;
            int t = traineeFrames != null ? traineeFrames.Count : 0;
            return Mathf.Max(c, t, 0);
        }

        public void Play()
        {
            bool hasAny = (coachFrames != null && coachFrames.Count > 0) || (traineeFrames != null && traineeFrames.Count > 0);
            if (!hasAny)
            {
                if (isUIHidden)
                {
                    ShowPlayErrorInHiddenUIMode();
                }
                else
                {
                    ShowStatus("⚠ ERROR: Cannot play — No .lsc motion clip loaded. Click 'LOAD COACH MOTION' or 'LOAD TRAINEE MOTION' to load kinematics.", ModernUITheme.BtnRecord);
                    Debug.LogError("[CoachTraineeSplitScreen] Cannot play: No motion clip imported.");
                }
                return;
            }

            int maxFrames = GetMaxFrames();
            // If already at or beyond the end of the clip, rewind to start before playing
            if (maxFrames > 0 && (floatFrameIndex >= maxFrames - 1 || currentFrame >= maxFrames - 1))
            {
                floatFrameIndex = 0f;
                currentFrame = 0;
                ApplyCurrentPoses();
                UpdateTimelineUI();
            }

            isPlaying = true;
            if (playPauseButtonText != null) playPauseButtonText.text = "⏸ PAUSE";
            if (playPauseButton != null) playPauseButton.GetComponent<Image>().color = ModernUITheme.BtnPause;

            ShowStatus("Playback: PLAYING (Press Space to Pause)", ModernUITheme.TextAccentGold);

            // Transition from unhidden UI to hidden UI when playing
            if (!isUIHidden && autoHideUIOnPlay)
            {
                wasHiddenByPlay = true;
                SetUIVisibility(false, true);
            }
        }

        public void Pause()
        {
            isPlaying = false;
            if (playPauseButtonText != null) playPauseButtonText.text = "▶ PLAY";
            if (playPauseButton != null) playPauseButton.GetComponent<Image>().color = ModernUITheme.BtnPlay;

            ShowStatus("Playback: PAUSED (Press Space to Play)", ModernUITheme.TextPrimary);

            // Transition back from hidden UI to unhidden UI when paused only if it was automatically hidden by playing
            if (isUIHidden && wasHiddenByPlay)
            {
                wasHiddenByPlay = false;
                SetUIVisibility(true, true);
            }
        }

        public void TogglePlayPause()
        {
            // Debounce guard to prevent double-execution from UI submit and keyboard event in same frame
            if (Time.frameCount == lastTogglePlayFrame || (Time.unscaledTime - lastTogglePlayTime) < 0.15f)
            {
                return;
            }
            lastTogglePlayFrame = Time.frameCount;
            lastTogglePlayTime = Time.unscaledTime;

            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }

            if (isPlaying)
            {
                Pause();
            }
            else
            {
                Play();
            }
        }

        #region UI Visibility & Immersive Mode

        private float lastClickTime = 0f;
        private Vector2 playButtonNormalPos = Vector2.zero;
        private bool playButtonNormalPosCaptured = false;

        /// <summary>
        /// Toggles visibility of all HUD overlays, headers, and timeline controls for an unobstructed 3D view.
        /// </summary>
        public void ToggleUIVisibility()
        {
            wasHiddenByPlay = false;
            SetUIVisibility(isUIHidden, true);
        }

        /// <summary>
        /// Helper to get or add a CanvasGroup component on a GameObject.
        /// </summary>
        private CanvasGroup GetOrAddCanvasGroup(GameObject go)
        {
            if (go == null) return null;
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = go.AddComponent<CanvasGroup>();
            }
            return cg;
        }

        /// <summary>
        /// Sets visibility of HUD overlays and deck elements. When hidden (immersive mode),
        /// the ONLY UI elements that remain visible on screen are the timeline bar, the play button,
        /// and the top-right floating unhide button. Smoothly transitions when animate is true.
        /// </summary>
        public void SetUIVisibility(bool visible, bool animate = true)
        {
            isUIHidden = !visible;
            if (visible)
            {
                DismissFloatingErrorBanner();
            }

            if (toggleUIButtonText != null)
            {
                toggleUIButtonText.text = visible ? "HIDE UI  [H]" : "SHOW UI  [H]";
            }
            if (toggleUIButton != null)
            {
                string icon = visible ? "icon_eye" : "icon_eye_closed";
                string label = visible ? "HIDE UI  [H]" : "SHOW UI  [H]";
                AttachOrUpdateButtonIcon(toggleUIButton.gameObject, icon, ModernUITheme.TextPrimary, label, ModernUITheme.TextPrimary, 14f, 6f);
            }
            if (floatingShowUIButton != null)
            {
                AttachOrUpdateButtonIcon(floatingShowUIButton.gameObject, "icon_eye", ModernUITheme.TextAccentCyan, "UNHIDE UI  [H]", ModernUITheme.TextAccentCyan, 14f, 6f);
            }

            if (playPauseButton != null)
            {
                TooltipTrigger.SetTooltip(playPauseButton, !visible
                    ? "<b>Play / Pause (Space)</b>\nClick 'UNHIDE UI', press [H], or double-click to restore full UI"
                    : "<b>Play / Pause (Space)</b>\nPlays or pauses motion playback across both viewports.");
            }

            if (!animate || !Application.isPlaying || !gameObject.activeInHierarchy)
            {
                if (uiTransitionCoroutine != null)
                {
                    StopCoroutine(uiTransitionCoroutine);
                    uiTransitionCoroutine = null;
                }
                ApplyUIVisibilityImmediate(visible);
            }
            else
            {
                if (uiTransitionCoroutine != null)
                {
                    StopCoroutine(uiTransitionCoroutine);
                }
                uiTransitionCoroutine = StartCoroutine(UIVisibilityTransitionRoutine(visible));
            }
        }

        /// <summary>
        /// Coroutine that smoothly transitions UI overlays, deck card backgrounds, clusters, and the floating unhide button.
        /// </summary>
        private IEnumerator UIVisibilityTransitionRoutine(bool targetVisible)
        {
            const float duration = 0.28f;
            float elapsed = 0f;

            // Prepare CanvasGroups
            var cgTop = GetOrAddCanvasGroup(topNavbar);
            var cgTrainee = GetOrAddCanvasGroup(traineeHUD);
            var cgCoach = GetOrAddCanvasGroup(coachHUD);
            var cgFloat = floatingShowUIButton != null ? GetOrAddCanvasGroup(floatingShowUIButton.gameObject) : null;

            Image deckImg = bottomTimelineDeck != null ? bottomTimelineDeck.GetComponent<Image>() : null;
            Outline deckOutline = bottomTimelineDeck != null ? bottomTimelineDeck.GetComponent<Outline>() : null;
            float targetDeckAlpha = targetVisible ? ModernUITheme.ResolvePanelBg.a : 0f;
            float startDeckAlpha = deckImg != null ? deckImg.color.a : (targetVisible ? 0f : ModernUITheme.ResolvePanelBg.a);

            float targetOutlineAlpha = targetVisible ? ModernUITheme.ResolveBorder.a : 0f;
            float startOutlineAlpha = deckOutline != null ? deckOutline.effectColor.a : (targetVisible ? 0f : ModernUITheme.ResolveBorder.a);

            Transform transportRow = bottomTimelineDeck != null ? bottomTimelineDeck.transform.Find("Transport_Row") : null;
            Transform leftCluster = transportRow != null ? transportRow.Find("Left_TimecodeCluster") : (timecodeText != null ? timecodeText.transform.parent : null);
            Transform rightCluster = transportRow != null ? transportRow.Find("Right_SyncOffsetCluster") : (offsetText != null ? offsetText.transform.parent : null);
            Transform centerCluster = transportRow != null ? transportRow.Find("Center_TransportCluster") : (playPauseButton != null ? playPauseButton.transform.parent : null);

            var cgLeft = leftCluster != null ? GetOrAddCanvasGroup(leftCluster.gameObject) : null;
            var cgRight = rightCluster != null ? GetOrAddCanvasGroup(rightCluster.gameObject) : null;
            var cgStatus = statusBannerText != null ? GetOrAddCanvasGroup(statusBannerText.gameObject) : null;

            List<CanvasGroup> secondaryCenterCGs = new List<CanvasGroup>();
            if (centerCluster != null)
            {
                for (int i = 0; i < centerCluster.childCount; i++)
                {
                    Transform child = centerCluster.GetChild(i);
                    if (playPauseButton != null && child == playPauseButton.transform) continue;
                    var scg = GetOrAddCanvasGroup(child.gameObject);
                    if (scg != null) secondaryCenterCGs.Add(scg);
                }
            }

            // Capture initial alphas to smoothly interpolate from whatever current state is (interruption-safe)
            float startTopAlpha = cgTop != null ? cgTop.alpha : (targetVisible ? 0f : 1f);
            float startTraineeAlpha = cgTrainee != null ? cgTrainee.alpha : (targetVisible ? 0f : 1f);
            float startCoachAlpha = cgCoach != null ? cgCoach.alpha : (targetVisible ? 0f : 1f);
            float startFloatAlpha = cgFloat != null ? cgFloat.alpha : (targetVisible ? 1f : 0f);
            float startLeftAlpha = cgLeft != null ? cgLeft.alpha : (targetVisible ? 0f : 1f);
            float startRightAlpha = cgRight != null ? cgRight.alpha : (targetVisible ? 0f : 1f);
            float startStatusAlpha = cgStatus != null ? cgStatus.alpha : (targetVisible ? 0f : 1f);

            float[] startSecondaryAlphas = new float[secondaryCenterCGs.Count];
            for (int i = 0; i < secondaryCenterCGs.Count; i++)
            {
                startSecondaryAlphas[i] = secondaryCenterCGs[i] != null ? secondaryCenterCGs[i].alpha : (targetVisible ? 0f : 1f);
            }

            CanvasGroup cgTraineePrompt = traineePrompt != null ? GetOrAddCanvasGroup(traineePrompt) : null;
            CanvasGroup cgCoachPrompt = coachPrompt != null ? GetOrAddCanvasGroup(coachPrompt) : null;
            float startTraineePromptAlpha = cgTraineePrompt != null ? cgTraineePrompt.alpha : (targetVisible ? 0f : 1f);
            float startCoachPromptAlpha = cgCoachPrompt != null ? cgCoachPrompt.alpha : (targetVisible ? 0f : 1f);

            RectTransform tRect = traineeSelectionFrame != null ? traineeSelectionFrame.GetComponent<RectTransform>() : null;
            RectTransform cRect = coachSelectionFrame != null ? coachSelectionFrame.GetComponent<RectTransform>() : null;
            float startOffset = tRect != null ? tRect.offsetMax.y : (targetVisible ? 0f : -44f);
            float endOffset = targetVisible ? -44f : 0f;

            // Handle smooth sliding of Play button
            RectTransform playBtnRect = playPauseButton != null ? playPauseButton.GetComponent<RectTransform>() : null;
            HorizontalLayoutGroup hlg = centerCluster != null ? centerCluster.GetComponent<HorizontalLayoutGroup>() : null;
            RectTransform ccRect = centerCluster as RectTransform;

            Vector2 startPlayPos = playBtnRect != null ? playBtnRect.anchoredPosition : Vector2.zero;
            Vector2 targetPlayPos;

            if (!targetVisible)
            {
                // When hiding: capture normal position if not already captured and valid
                if (!playButtonNormalPosCaptured && playBtnRect != null && playBtnRect.anchoredPosition != Vector2.zero)
                {
                    playButtonNormalPos = playBtnRect.anchoredPosition;
                    playButtonNormalPosCaptured = true;
                }
                targetPlayPos = Vector2.zero;
            }
            else
            {
                // When unhiding: resolve normal transport slot position
                if (!playButtonNormalPosCaptured && centerCluster != null && playBtnRect != null)
                {
                    if (hlg != null) hlg.enabled = true;
                    for (int i = 0; i < centerCluster.childCount; i++)
                    {
                        centerCluster.GetChild(i).gameObject.SetActive(true);
                    }
                    if (ccRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(ccRect);
                    playButtonNormalPos = playBtnRect.anchoredPosition;
                    playButtonNormalPosCaptured = true;
                }
                targetPlayPos = playButtonNormalPosCaptured ? playButtonNormalPos : Vector2.zero;
            }

            // When becoming visible, activate immediately with alpha 0 so they fade in smoothly
            if (targetVisible)
            {
                if (topNavbar != null) topNavbar.SetActive(true);
                if (traineeHUD != null) traineeHUD.SetActive(true);
                if (coachHUD != null) coachHUD.SetActive(true);
                if (statusBannerText != null) statusBannerText.gameObject.SetActive(true);
                if (leftCluster != null) leftCluster.gameObject.SetActive(true);
                if (rightCluster != null) rightCluster.gameObject.SetActive(true);
                if (deckImg != null) deckImg.enabled = true;
                if (deckOutline != null) deckOutline.enabled = true;

                UpdatePromptVisibility();

                if (centerCluster != null)
                {
                    for (int i = 0; i < centerCluster.childCount; i++)
                    {
                        Transform child = centerCluster.GetChild(i);
                        child.gameObject.SetActive(true);
                    }
                }
            }
            else
            {
                // When hiding, activate floating button so it fades in smoothly
                if (floatingShowUIButton != null)
                {
                    floatingShowUIButton.gameObject.SetActive(true);
                }
                if (deckOutline != null) deckOutline.enabled = true;
                if (deckImg != null) deckImg.enabled = true;
            }

            // Disable HorizontalLayoutGroup during the smooth slide so it doesn't fight manual positioning
            if (hlg != null) hlg.enabled = false;
            if (playBtnRect != null) playBtnRect.anchoredPosition = startPlayPos;

            // Disable raycasts during animation
            if (cgTop != null) cgTop.blocksRaycasts = false;
            if (cgTrainee != null) cgTrainee.blocksRaycasts = false;
            if (cgCoach != null) cgCoach.blocksRaycasts = false;
            if (cgFloat != null) cgFloat.blocksRaycasts = false;
            if (cgLeft != null) cgLeft.blocksRaycasts = false;
            if (cgRight != null) cgRight.blocksRaycasts = false;
            if (cgStatus != null) cgStatus.blocksRaycasts = false;
            if (cgTraineePrompt != null) cgTraineePrompt.blocksRaycasts = false;
            if (cgCoachPrompt != null) cgCoachPrompt.blocksRaycasts = false;
            foreach (var scg in secondaryCenterCGs) if (scg != null) scg.blocksRaycasts = false;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                float targetMainAlpha = targetVisible ? 1f : 0f;
                float targetFloatAlpha = targetVisible ? 0f : 1f;

                if (cgTop != null) cgTop.alpha = Mathf.Lerp(startTopAlpha, targetMainAlpha, smoothT);
                if (cgTrainee != null) cgTrainee.alpha = Mathf.Lerp(startTraineeAlpha, targetMainAlpha, smoothT);
                if (cgCoach != null) cgCoach.alpha = Mathf.Lerp(startCoachAlpha, targetMainAlpha, smoothT);
                if (cgLeft != null) cgLeft.alpha = Mathf.Lerp(startLeftAlpha, targetMainAlpha, smoothT);
                if (cgRight != null) cgRight.alpha = Mathf.Lerp(startRightAlpha, targetMainAlpha, smoothT);
                if (cgStatus != null) cgStatus.alpha = Mathf.Lerp(startStatusAlpha, targetMainAlpha, smoothT);
                if (cgFloat != null) cgFloat.alpha = Mathf.Lerp(startFloatAlpha, targetFloatAlpha, smoothT);

                if (cgTraineePrompt != null && traineePrompt != null && traineePrompt.activeSelf)
                    cgTraineePrompt.alpha = Mathf.Lerp(startTraineePromptAlpha, targetMainAlpha, smoothT);
                if (cgCoachPrompt != null && coachPrompt != null && coachPrompt.activeSelf)
                    cgCoachPrompt.alpha = Mathf.Lerp(startCoachPromptAlpha, targetMainAlpha, smoothT);

                for (int i = 0; i < secondaryCenterCGs.Count; i++)
                {
                    if (secondaryCenterCGs[i] != null)
                    {
                        secondaryCenterCGs[i].alpha = Mathf.Lerp(startSecondaryAlphas[i], targetMainAlpha, smoothT);
                    }
                }

                if (deckImg != null)
                {
                    Color c = deckImg.color;
                    c.a = Mathf.Lerp(startDeckAlpha, targetDeckAlpha, smoothT);
                    deckImg.color = c;
                }

                if (deckOutline != null)
                {
                    Color oc = deckOutline.effectColor;
                    oc.a = Mathf.Lerp(startOutlineAlpha, targetOutlineAlpha, smoothT);
                    deckOutline.effectColor = oc;
                }

                if (playBtnRect != null)
                {
                    playBtnRect.anchoredPosition = Vector2.Lerp(startPlayPos, targetPlayPos, smoothT);
                }

                float currOffset = Mathf.Lerp(startOffset, endOffset, smoothT);
                if (tRect != null) tRect.offsetMax = new Vector2(tRect.offsetMax.x, currOffset);
                if (cRect != null) cRect.offsetMax = new Vector2(cRect.offsetMax.x, currOffset);

                yield return null;
            }

            ApplyUIVisibilityImmediate(targetVisible);
            uiTransitionCoroutine = null;
        }

        /// <summary>
        /// Applies the UI visibility state immediately without animation.
        /// </summary>
        public void ApplyUIVisibilityImmediate(bool visible)
        {
            isUIHidden = !visible;

            if (topNavbar != null)
            {
                topNavbar.SetActive(visible);
                var cg = topNavbar.GetComponent<CanvasGroup>();
                if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; cg.interactable = visible; }
            }
            if (traineeHUD != null)
            {
                traineeHUD.SetActive(visible);
                var cg = traineeHUD.GetComponent<CanvasGroup>();
                if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; cg.interactable = visible; }
            }
            if (coachHUD != null)
            {
                coachHUD.SetActive(visible);
                var cg = coachHUD.GetComponent<CanvasGroup>();
                if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; cg.interactable = visible; }
            }

            if (floatingShowUIButton != null)
            {
                floatingShowUIButton.gameObject.SetActive(!visible);
                var cg = floatingShowUIButton.GetComponent<CanvasGroup>();
                if (cg != null) { cg.alpha = visible ? 0f : 1f; cg.blocksRaycasts = !visible; cg.interactable = !visible; }
            }

            // Ensure empty state warning placeholders stay hidden while UI is hidden
            if (coachPrompt != null)
            {
                var cg = coachPrompt.GetComponent<CanvasGroup>();
                if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; cg.interactable = visible; }
                if (!visible) coachPrompt.SetActive(false);
            }
            if (traineePrompt != null)
            {
                var cg = traineePrompt.GetComponent<CanvasGroup>();
                if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; cg.interactable = visible; }
                if (!visible) traineePrompt.SetActive(false);
            }
            if (visible) UpdatePromptVisibility();

            // When hiding UI elements, the bottom deck displays ONLY the timeline bar and play button
            if (bottomTimelineDeck != null)
            {
                bottomTimelineDeck.SetActive(true);

                // Deck background card image & border: hide when immersive, restore when visible
                var deckImg = bottomTimelineDeck.GetComponent<Image>();
                if (deckImg != null)
                {
                    deckImg.enabled = visible;
                    Color c = deckImg.color;
                    c.a = visible ? ModernUITheme.ResolvePanelBg.a : 0f;
                    deckImg.color = c;
                }
                var deckOutline = bottomTimelineDeck.GetComponent<Outline>();
                if (deckOutline != null)
                {
                    deckOutline.enabled = visible;
                    Color oc = deckOutline.effectColor;
                    oc.a = visible ? ModernUITheme.ResolveBorder.a : 0f;
                    deckOutline.effectColor = oc;
                }

                // Status banner: hide when immersive, restore when visible
                if (statusBannerText != null)
                {
                    statusBannerText.gameObject.SetActive(visible);
                    var cg = statusBannerText.GetComponent<CanvasGroup>();
                    if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; }
                }

                // Dual timeline bars & scrubber: always active
                Transform dualTimelineRow = bottomTimelineDeck.transform.Find("Dual_TimelineRow");
                if (dualTimelineRow != null)
                {
                    dualTimelineRow.gameObject.SetActive(true);
                }
                if (traineeTimelineBar != null) traineeTimelineBar.gameObject.SetActive(true);
                if (coachTimelineBar != null) coachTimelineBar.gameObject.SetActive(true);
                if (timelineSlider != null)
                {
                    timelineSlider.gameObject.SetActive(true);
                }

                // Left cluster (Timecode & frame counter): hide when immersive, restore when visible
                Transform transportRow = bottomTimelineDeck.transform.Find("Transport_Row");
                Transform leftCluster = transportRow != null ? transportRow.Find("Left_TimecodeCluster") : (timecodeText != null ? timecodeText.transform.parent : null);
                if (leftCluster != null)
                {
                    leftCluster.gameObject.SetActive(visible);
                    var cg = leftCluster.GetComponent<CanvasGroup>();
                    if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; }
                }

                // Right cluster (Sync offset alignment): hide when immersive, restore when visible
                Transform rightCluster = transportRow != null ? transportRow.Find("Right_SyncOffsetCluster") : (offsetText != null ? offsetText.transform.parent : null);
                if (rightCluster != null)
                {
                    rightCluster.gameObject.SetActive(visible);
                    var cg = rightCluster.GetComponent<CanvasGroup>();
                    if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; }
                }

                // Center cluster (Transport controls): keep ONLY the play button active when immersive
                Transform centerCluster = transportRow != null ? transportRow.Find("Center_TransportCluster") : (playPauseButton != null ? playPauseButton.transform.parent : null);
                if (centerCluster != null)
                {
                    HorizontalLayoutGroup hlg = centerCluster.GetComponent<HorizontalLayoutGroup>();
                    if (hlg != null) hlg.enabled = true;

                    for (int i = 0; i < centerCluster.childCount; i++)
                    {
                        Transform child = centerCluster.GetChild(i);
                        if (playPauseButton != null && child == playPauseButton.transform)
                        {
                            child.gameObject.SetActive(true);
                            var cg = child.GetComponent<CanvasGroup>();
                            if (cg != null) { cg.alpha = 1f; cg.blocksRaycasts = true; cg.interactable = true; }
                        }
                        else
                        {
                            child.gameObject.SetActive(visible);
                            var cg = child.GetComponent<CanvasGroup>();
                            if (cg != null) { cg.alpha = visible ? 1f : 0f; cg.blocksRaycasts = visible; cg.interactable = visible; }
                        }
                    }

                    if (centerCluster is RectTransform ccRect)
                    {
                        LayoutRebuilder.ForceRebuildLayoutImmediate(ccRect);
                    }

                    if (visible && playPauseButton != null)
                    {
                        RectTransform pRT = playPauseButton.GetComponent<RectTransform>();
                        if (pRT != null && pRT.anchoredPosition != Vector2.zero)
                        {
                            playButtonNormalPos = pRT.anchoredPosition;
                            playButtonNormalPosCaptured = true;
                        }
                    }
                }
                else
                {
                    if (playPauseButton != null) playPauseButton.gameObject.SetActive(true);
                }
            }

            // Update selection frames for immersive mode
            if (traineeSelectionFrame != null)
            {
                RectTransform tRect = traineeSelectionFrame.GetComponent<RectTransform>();
                if (tRect != null)
                {
                    tRect.offsetMax = new Vector2(tRect.offsetMax.x, visible ? -44f : 0f);
                }
            }
            if (coachSelectionFrame != null)
            {
                RectTransform cRect = coachSelectionFrame.GetComponent<RectTransform>();
                if (cRect != null)
                {
                    cRect.offsetMax = new Vector2(cRect.offsetMax.x, visible ? -44f : 0f);
                }
            }
        }

        #endregion

        #region Floating Error Notifications

        /// <summary>
        /// Displays an error when attempting to play in Hide UI mode without an imported motion clip.
        /// Flashes the play button red, logs an error, and shows a floating notification banner.
        /// </summary>
        public void ShowPlayErrorInHiddenUIMode(string customMessage = null)
        {
            string msg = string.IsNullOrEmpty(customMessage)
                ? "⚠ ERROR: Cannot play — No motion clip imported! Press [H] to unhide UI."
                : customMessage;

            Debug.LogError($"[CoachTraineeSplitScreen] Cannot play in Hide UI mode: {msg}");

            ShowFloatingErrorBanner(msg);

            if (playPauseButton != null)
            {
                if (playErrorFlashCoroutine != null) StopCoroutine(playErrorFlashCoroutine);
                playErrorFlashCoroutine = StartCoroutine(FlashPlayButtonErrorRoutine());
            }

            if (statusBannerText != null)
            {
                statusBannerText.text = msg;
                statusBannerText.color = ModernUITheme.BtnRecord;
            }
        }

        /// <summary>
        /// Shows a sleek floating on-screen error banner that remains visible even when HUD overlays are hidden.
        /// </summary>
        public void ShowFloatingErrorBanner(string message, float duration = 3.5f)
        {
            EnsureFloatingErrorBanner();

            if (floatingErrorBanner == null) return;

            if (floatingErrorText != null)
            {
                floatingErrorText.text = message;
            }

            floatingErrorBanner.gameObject.SetActive(true);
            floatingErrorBanner.transform.SetAsLastSibling();

            if (floatingErrorCoroutine != null)
            {
                StopCoroutine(floatingErrorCoroutine);
            }
            floatingErrorCoroutine = StartCoroutine(FloatingErrorBannerRoutine(duration));
        }

        public void DismissFloatingErrorBanner()
        {
            if (floatingErrorCoroutine != null)
            {
                StopCoroutine(floatingErrorCoroutine);
                floatingErrorCoroutine = null;
            }
            if (floatingErrorBanner != null)
            {
                var cg = floatingErrorBanner.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 0f;
                floatingErrorBanner.gameObject.SetActive(false);
            }
        }

        private IEnumerator FloatingErrorBannerRoutine(float duration)
        {
            if (floatingErrorBanner == null) yield break;

            var cg = floatingErrorBanner.GetComponent<CanvasGroup>();
            if (cg == null) cg = floatingErrorBanner.gameObject.AddComponent<CanvasGroup>();

            RectTransform rt = floatingErrorBanner.GetComponent<RectTransform>();
            Vector2 basePos = new Vector2(0f, 85f);
            if (rt != null) rt.anchoredPosition = basePos;

            // Subtle tactile shake
            if (rt != null)
            {
                float[] shakeOffsets = new float[] { -8f, 8f, -5f, 5f, -2f, 2f, 0f };
                foreach (float off in shakeOffsets)
                {
                    rt.anchoredPosition = new Vector2(off, basePos.y);
                    yield return new WaitForSecondsRealtime(0.025f);
                }
                rt.anchoredPosition = basePos;
            }

            cg.alpha = 1f;
            cg.blocksRaycasts = true;

            yield return new WaitForSecondsRealtime(duration);

            float fadeElapsed = 0f;
            const float fadeDuration = 0.35f;
            while (fadeElapsed < fadeDuration)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                if (cg != null) cg.alpha = Mathf.Lerp(1f, 0f, fadeElapsed / fadeDuration);
                yield return null;
            }

            if (cg != null)
            {
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
            }
            if (floatingErrorBanner != null) floatingErrorBanner.gameObject.SetActive(false);
            floatingErrorCoroutine = null;
        }

        private IEnumerator FlashPlayButtonErrorRoutine()
        {
            if (playPauseButton == null) yield break;

            Image img = playPauseButton.GetComponent<Image>();
            Color originalColor = ModernUITheme.BtnPlay;
            string originalText = playPauseButtonText != null ? playPauseButtonText.text : "▶ PLAY";

            if (img != null) img.color = ModernUITheme.BtnRecord;
            if (playPauseButtonText != null) playPauseButtonText.text = "⚠ NO CLIP";

            yield return new WaitForSecondsRealtime(1.2f);

            if (!isPlaying)
            {
                if (img != null) img.color = originalColor;
                if (playPauseButtonText != null) playPauseButtonText.text = originalText;
            }
            playErrorFlashCoroutine = null;
        }

        public void EnsureFloatingErrorBanner(Canvas canvas = null)
        {
            if (canvas == null)
            {
                canvas = GetComponentInParent<Canvas>();
                if (canvas == null)
                {
                    var cGO = GameObject.Find("Canvas");
                    if (cGO != null) canvas = cGO.GetComponent<Canvas>();
                }
                if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            }
            if (canvas == null) return;

            if (floatingErrorBanner == null)
            {
                Transform existing = canvas.transform.Find("SplitScreen_FloatingErrorBanner");
                if (existing != null)
                {
                    floatingErrorBanner = existing.GetComponent<RectTransform>();
                    floatingErrorText = existing.GetComponentInChildren<TextMeshProUGUI>();
                }
                else
                {
                    GameObject bannerGO = new GameObject("SplitScreen_FloatingErrorBanner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button));
                    bannerGO.transform.SetParent(canvas.transform, false);
                    RectTransform rt = bannerGO.GetComponent<RectTransform>();
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(0f, 146f);
                    rt.sizeDelta = new Vector2(580f, 38f);

                    Image img = bannerGO.GetComponent<Image>();
                    img.color = new Color(0.14f, 0.08f, 0.09f, 0.96f);
                    ModernUITheme.ApplyCardOutline(bannerGO, ModernUITheme.BtnRecord);
                    var shadow = bannerGO.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
                    shadow.effectDistance = new Vector2(0f, -2f);

                    CanvasGroup cg = bannerGO.GetComponent<CanvasGroup>();
                    cg.alpha = 0f;
                    cg.blocksRaycasts = false;

                    Button btn = bannerGO.GetComponent<Button>();
                    btn.targetGraphic = img;
                    var nav = btn.navigation;
                    nav.mode = Navigation.Mode.None;
                    btn.navigation = nav;
                    btn.onClick.AddListener(() => {
                        SetUIVisibility(true, true);
                        DismissFloatingErrorBanner();
                    });

                    GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtGO.transform.SetParent(bannerGO.transform, false);
                    RectTransform tr = txtGO.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                    tr.offsetMin = new Vector2(16f, 0f); tr.offsetMax = new Vector2(-16f, 0f);
                    TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                    tmp.text = "⚠ ERROR: Cannot play — No motion clip imported! Press [H] to unhide UI.";
                    tmp.fontSize = 11;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.color = new Color(1f, 0.70f, 0.70f, 1f);
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.raycastTarget = false;

                    floatingErrorBanner = rt;
                    floatingErrorText = tmp;
                    bannerGO.SetActive(false);
                }
            }
        }

        #endregion

        public void StepFrames(int delta)
        {
            Pause();
            ScrubToFrame(currentFrame + delta);
        }

        public void ScrubToFrame(int frame)
        {
            int maxFrames = GetMaxFrames();
            currentFrame = Mathf.Clamp(frame, 0, Mathf.Max(0, maxFrames - 1));
            floatFrameIndex = currentFrame;

            ApplyCurrentPoses();
            UpdateTimelineUI();
        }

        private void OnSliderScrubbed(float val)
        {
            isUserScrubbing = true;
            int targetF = Mathf.RoundToInt(val);
            if (targetF != currentFrame)
            {
                ScrubToFrame(targetF);
            }
        }

        private void OnTraineeTimelineScrubbed(int traineeFrame)
        {
            isUserScrubbing = true;
            if (traineeFrame != currentFrame)
            {
                ScrubToFrame(traineeFrame);
            }
        }

        private void OnCoachTimelineScrubbed(int coachFrame)
        {
            isUserScrubbing = true;
            int targetBaseFrame = coachFrame - coachFrameOffset;
            if (targetBaseFrame != currentFrame)
            {
                ScrubToFrame(targetBaseFrame);
            }
        }

        #region 4-Stage Motion Detection & Navigation

        public struct StageBoundaryInfo
        {
            public string stageName;
            public int startFrame;
            public int endFrame;
            public SplitScreenTargetSide sourceSide;
        }

        /// <summary>
        /// Jumps playhead backward to the first frame of the previous detected stage motion
        /// (Run-Up, Preparation, Kick, Follow-Through).
        /// </summary>
        public void JumpToPrevStage()
        {
            bool hasAny = (coachFrames != null && coachFrames.Count > 0) || (traineeFrames != null && traineeFrames.Count > 0);
            if (!hasAny)
            {
                ShowStatus("No motion clip loaded in Split Screen.", ModernUITheme.BtnRecord);
                return;
            }

            if (isPlaying) Pause();

            var stages = GetDetectedStageBoundaries();
            if (stages == null || stages.Count == 0)
            {
                AutoDetectFourStagesInternal(triggeredByUserButton: false);
                stages = GetDetectedStageBoundaries();
            }

            if (stages == null || stages.Count == 0)
            {
                ShowStatus("No motion stages detected in loaded clips.", ModernUITheme.TextAccentGold);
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
                ScrubToFrame(targetFrame);
                ShowStatus($"⏮ Jumped to {targetName}: Frame {targetFrame}", ModernUITheme.TextAccentCyan);
            }
            else
            {
                var first = stages[0];
                ShowStatus($"Already at earliest stage: {first.stageName} (Frame {first.startFrame})", ModernUITheme.TextSecondary);
            }
        }

        /// <summary>
        /// Jumps playhead forward to the first frame of the next detected stage motion
        /// (Run-Up, Preparation, Kick, Follow-Through).
        /// </summary>
        public void JumpToNextStage()
        {
            bool hasAny = (coachFrames != null && coachFrames.Count > 0) || (traineeFrames != null && traineeFrames.Count > 0);
            if (!hasAny)
            {
                ShowStatus("No motion clip loaded in Split Screen.", ModernUITheme.BtnRecord);
                return;
            }

            if (isPlaying) Pause();

            var stages = GetDetectedStageBoundaries();
            if (stages == null || stages.Count == 0)
            {
                AutoDetectFourStagesInternal(triggeredByUserButton: false);
                stages = GetDetectedStageBoundaries();
            }

            if (stages == null || stages.Count == 0)
            {
                ShowStatus("No motion stages detected in loaded clips.", ModernUITheme.TextAccentGold);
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
                ScrubToFrame(targetFrame);
                ShowStatus($"⏭ Jumped to {targetName}: Frame {targetFrame}", ModernUITheme.TextAccentCyan);
            }
            else
            {
                var last = stages[stages.Count - 1];
                ShowStatus($"Already at final stage: {last.stageName} (Frame {last.startFrame})", ModernUITheme.TextSecondary);
            }
        }

        /// <summary>
        /// Automatically detects the 4 biomechanical motion stages (Run-Up, Preparation, Kick, and Follow-Through)
        /// for BOTH Coach benchmark and Trainee attempt simultaneously when the user clicks "AUTO DETECT".
        /// </summary>
        public void AutoDetectFourStages()
        {
            AutoDetectFourStagesInternal(triggeredByUserButton: true);
        }

        private void AutoDetectFourStagesInternal(bool triggeredByUserButton)
        {
            bool hasCoach = coachFrames != null && coachFrames.Count >= 10;
            bool hasTrainee = traineeFrames != null && traineeFrames.Count >= 10;

            if (!hasCoach && !hasTrainee)
            {
                if (triggeredByUserButton)
                {
                    ShowStatus("⚠ Cannot auto-detect stages: No motion clip loaded for Coach or Trainee.", ModernUITheme.BtnRecord);
                }
                return;
            }

            int detectedCoachCount = 0;
            int detectedTraineeCount = 0;

            // 1. Detect Coach Stages if motion loaded
            if (hasCoach)
            {
                float fps = (currentCoachClip?.metadata?.fps > 0) ? currentCoachClip.metadata.fps : 60f;
                coachDetectionResult = KickStageDetector.DetectStages(coachFrames, fps, KickLegPreference.AutoDetect);
                if (coachDetectionResult != null && coachDetectionResult.success)
                {
                    if (currentCoachClip != null)
                    {
                        ApplyDetectionResultToClip(currentCoachClip, coachDetectionResult, fps);
                    }
                    detectedCoachCount = CountDetectedStages(coachDetectionResult);
                    Debug.Log($"[CoachTraineeSplitScreen] Detected {detectedCoachCount} stages for Coach benchmark.");
                }
            }

            // 2. Detect Trainee Stages if motion loaded
            if (hasTrainee)
            {
                float fps = (currentTraineeClip?.metadata?.fps > 0) ? currentTraineeClip.metadata.fps : 60f;
                traineeDetectionResult = KickStageDetector.DetectStages(traineeFrames, fps, KickLegPreference.AutoDetect);
                if (traineeDetectionResult != null && traineeDetectionResult.success)
                {
                    if (currentTraineeClip != null)
                    {
                        ApplyDetectionResultToClip(currentTraineeClip, traineeDetectionResult, fps);
                    }
                    detectedTraineeCount = CountDetectedStages(traineeDetectionResult);
                    Debug.Log($"[CoachTraineeSplitScreen] Detected {detectedTraineeCount} stages for Trainee attempt.");
                }
            }

            // Sync with session attempt & benchmark
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
            if (fileMgr != null)
            {
                if (currentCoachClip != null && fileMgr.CurrentCoachStandard != null)
                {
                    fileMgr.CurrentCoachStandard.keyPoses = new List<KeyPoseData>(currentCoachClip.keyPoses);
                    fileMgr.CurrentCoachStandard.metadata.hasKeyPoses = currentCoachClip.metadata.hasKeyPoses;
                }
                if (currentTraineeClip != null && fileMgr.CurrentTraineeAttempt != null)
                {
                    fileMgr.CurrentTraineeAttempt.keyPoses = new List<KeyPoseData>(currentTraineeClip.keyPoses);
                    fileMgr.CurrentTraineeAttempt.metadata.hasKeyPoses = currentTraineeClip.metadata.hasKeyPoses;
                }
            }

            // Select active detection result
            KickStageDetectionResult activeResult = null;
            LeSoCoClip activeClip = null;

            if (lastClickedSide == SplitScreenTargetSide.Coach && coachDetectionResult != null && coachDetectionResult.success)
            {
                activeResult = coachDetectionResult;
                activeClip = currentCoachClip;
            }
            else if (lastClickedSide == SplitScreenTargetSide.Trainee && traineeDetectionResult != null && traineeDetectionResult.success)
            {
                activeResult = traineeDetectionResult;
                activeClip = currentTraineeClip;
            }
            else if (coachDetectionResult != null && coachDetectionResult.success)
            {
                activeResult = coachDetectionResult;
                activeClip = currentCoachClip;
            }
            else if (traineeDetectionResult != null && traineeDetectionResult.success)
            {
                activeResult = traineeDetectionResult;
                activeClip = currentTraineeClip;
            }

            ActiveDetectionResult = activeResult;
            ActiveClip = activeClip;

            if (!triggeredByUserButton)
            {
                return;
            }

            // Arm Coach UI & Split Screen stage playback HUD exclusively when user clicked "AUTO DETECT"
            HandoffCoachAutoDetected = hasCoach && coachDetectionResult != null && coachDetectionResult.success;
            HandoffCoachDetectionResult = HandoffCoachAutoDetected ? coachDetectionResult : null;
            if (HandoffCoachAutoDetected)
            {
                HandoffCoachClip = currentCoachClip;
                if (string.IsNullOrEmpty(HandoffCoachPath) && fileMgr != null) HandoffCoachPath = fileMgr.LoadedCoachFilePath;
            }

            HandoffTraineeAutoDetected = hasTrainee && traineeDetectionResult != null && traineeDetectionResult.success;
            HandoffTraineeDetectionResult = HandoffTraineeAutoDetected ? traineeDetectionResult : null;
            if (HandoffTraineeAutoDetected)
            {
                HandoffTraineeClip = currentTraineeClip;
                if (string.IsNullOrEmpty(HandoffTraineePath) && fileMgr != null) HandoffTraineePath = fileMgr.LoadedTraineeFilePath;
            }

            if (HandoffCoachAutoDetected || HandoffTraineeAutoDetected)
            {
                MotionStagePlayingPopup.EnsureInstance();
                MotionStagePlayingPopup.ArmFromSplitScreenAutoDetect(
                    HandoffCoachDetectionResult,
                    currentCoachClip,
                    HandoffTraineeDetectionResult,
                    currentTraineeClip,
                    lastClickedSide == SplitScreenTargetSide.Coach);
            }

            // Update Timeline visuals (stage colored highlights / markers on scrubber)
            UpdateTimelineStageHighlights();

            // Status message
            if (hasCoach && hasTrainee)
            {
                ShowStatus($"Auto-detected 4 stages for BOTH Coach ({detectedCoachCount} stages) & Trainee ({detectedTraineeCount} stages)!", ModernUITheme.TextAccentCyan);
            }
            else if (hasCoach)
            {
                ShowStatus($"Auto-detected 4 stages for Coach Benchmark ({detectedCoachCount} stages)! (Trainee clip not loaded)", ModernUITheme.TextAccentCyan);
            }
            else
            {
                ShowStatus($"Auto-detected 4 stages for Trainee Attempt ({detectedTraineeCount} stages)! (Coach clip not loaded)", ModernUITheme.TextAccentCyan);
            }

            // Present MotionStagesPrompt summary dialog inside Split Screen
            if (activeResult != null)
            {
                MotionStagesPrompt.Show(activeClip, activeResult);
            }
        }

        private int CountDetectedStages(KickStageDetectionResult result)
        {
            if (result == null) return 0;
            int count = 0;
            if (result.isRunDetected) count++;
            if (result.isPreparationDetected) count++;
            if (result.isKickDetected) count++;
            if (result.isFollowThroughDetected) count++;
            return count;
        }

        private void ApplyDetectionResultToClip(LeSoCoClip clip, KickStageDetectionResult result, float fps)
        {
            if (clip == null || result == null) return;

            int clipFrames = (clip.metadata != null && clip.metadata.frameCount > 0) ? clip.metadata.frameCount : clip.frameCount;
            int maxIdx = Mathf.Max(0, clipFrames > 0 ? clipFrames - 1 : (result.totalFrameCount > 0 ? result.totalFrameCount - 1 : 100));
            var detectedPoses = new List<KeyPoseData>();

            if (result.isRunDetected)
            {
                int rStart = Mathf.Clamp(result.runStartFrame, 0, maxIdx);
                int rEnd = Mathf.Clamp(result.runEndFrame, rStart, maxIdx);
                KeyPoseData runPose = result.runUp.ToKeyPoseData(1);
                runPose.name = "Run";
                runPose.stageType = KeyPoseStageType.RunUp.ToString();
                runPose.frameIndex = Mathf.Clamp(result.runPeakFrame, rStart, rEnd);
                runPose.coachReferenceFrame = runPose.frameIndex;
                runPose.timeStamp = (float)runPose.frameIndex / fps;
                detectedPoses.Add(runPose);
            }

            if (result.isPreparationDetected)
            {
                int pStart = Mathf.Clamp(result.prepStartFrame, 0, maxIdx);
                int pEnd = Mathf.Clamp(result.prepEndFrame, pStart, maxIdx);
                KeyPoseData prepPose = result.preparation.ToKeyPoseData(detectedPoses.Count + 1);
                prepPose.name = "Preparation";
                prepPose.stageType = KeyPoseStageType.WindUp.ToString();
                prepPose.frameIndex = Mathf.Clamp(result.prepPeakFrame, pStart, pEnd);
                prepPose.coachReferenceFrame = prepPose.frameIndex;
                prepPose.timeStamp = (float)prepPose.frameIndex / fps;
                detectedPoses.Add(prepPose);
            }

            if (result.isKickDetected)
            {
                int kStart = Mathf.Clamp(result.kickStartFrame, 0, maxIdx);
                int kEnd = Mathf.Clamp(result.kickEndFrame, kStart, maxIdx);
                KeyPoseData kickPose = result.ballContact.ToKeyPoseData(detectedPoses.Count + 1);
                kickPose.name = "Kick";
                kickPose.stageType = KeyPoseStageType.Impact.ToString();
                kickPose.frameIndex = Mathf.Clamp(result.kickImpactFrame, kStart, kEnd);
                kickPose.coachReferenceFrame = kickPose.frameIndex;
                kickPose.timeStamp = (float)kickPose.frameIndex / fps;
                detectedPoses.Add(kickPose);
            }

            if (result.isFollowThroughDetected)
            {
                int fStart = Mathf.Clamp(result.followStartFrame, 0, maxIdx);
                int fEnd = Mathf.Clamp(result.followEndFrame, fStart, maxIdx);
                KeyPoseData followPose = result.followThrough.ToKeyPoseData(detectedPoses.Count + 1);
                followPose.name = "Follow-Through";
                followPose.stageType = KeyPoseStageType.FollowThrough.ToString();
                followPose.frameIndex = Mathf.Clamp(result.followApexFrame, fStart, fEnd);
                followPose.coachReferenceFrame = followPose.frameIndex;
                followPose.timeStamp = (float)followPose.frameIndex / fps;
                detectedPoses.Add(followPose);
            }

            clip.keyPoses = detectedPoses;
            if (clip.metadata != null)
            {
                clip.metadata.hasKeyPoses = detectedPoses.Count > 0;
            }
        }

        public List<StageBoundaryInfo> GetDetectedStageBoundaries()
        {
            EnsureStagesDetected();

            var list = new List<StageBoundaryInfo>();
            int maxF = Mathf.Max(0, GetMaxFrames() - 1);

            KickStageDetectionResult primaryResult = null;
            SplitScreenTargetSide primarySide = lastClickedSide;

            if (lastClickedSide == SplitScreenTargetSide.Coach && coachDetectionResult != null && coachDetectionResult.success)
            {
                primaryResult = coachDetectionResult;
                primarySide = SplitScreenTargetSide.Coach;
            }
            else if (lastClickedSide == SplitScreenTargetSide.Trainee && traineeDetectionResult != null && traineeDetectionResult.success)
            {
                primaryResult = traineeDetectionResult;
                primarySide = SplitScreenTargetSide.Trainee;
            }
            else if (coachDetectionResult != null && coachDetectionResult.success)
            {
                primaryResult = coachDetectionResult;
                primarySide = SplitScreenTargetSide.Coach;
            }
            else if (traineeDetectionResult != null && traineeDetectionResult.success)
            {
                primaryResult = traineeDetectionResult;
                primarySide = SplitScreenTargetSide.Trainee;
            }

            if (primaryResult != null)
            {
                if (primaryResult.isRunDetected)
                {
                    list.Add(new StageBoundaryInfo
                    {
                        stageName = "Run-Up",
                        startFrame = Mathf.Clamp(primaryResult.runStartFrame, 0, maxF),
                        endFrame = Mathf.Clamp(primaryResult.runEndFrame, 0, maxF),
                        sourceSide = primarySide
                    });
                }
                if (primaryResult.isPreparationDetected)
                {
                    list.Add(new StageBoundaryInfo
                    {
                        stageName = "Preparation",
                        startFrame = Mathf.Clamp(primaryResult.prepStartFrame, 0, maxF),
                        endFrame = Mathf.Clamp(primaryResult.prepEndFrame, 0, maxF),
                        sourceSide = primarySide
                    });
                }
                if (primaryResult.isKickDetected)
                {
                    list.Add(new StageBoundaryInfo
                    {
                        stageName = "Kick",
                        startFrame = Mathf.Clamp(primaryResult.kickStartFrame, 0, maxF),
                        endFrame = Mathf.Clamp(primaryResult.kickEndFrame, 0, maxF),
                        sourceSide = primarySide
                    });
                }
                if (primaryResult.isFollowThroughDetected)
                {
                    list.Add(new StageBoundaryInfo
                    {
                        stageName = "Follow-Through",
                        startFrame = Mathf.Clamp(primaryResult.followStartFrame, 0, maxF),
                        endFrame = Mathf.Clamp(primaryResult.followEndFrame, 0, maxF),
                        sourceSide = primarySide
                    });
                }
            }

            LeSoCoClip activeClip = (primarySide == SplitScreenTargetSide.Coach ? currentCoachClip : currentTraineeClip) ?? currentCoachClip ?? currentTraineeClip;
            if (list.Count == 0 && activeClip != null && activeClip.keyPoses != null)
            {
                foreach (var kp in activeClip.keyPoses)
                {
                    if (kp == null) continue;
                    string sName = !string.IsNullOrEmpty(kp.name) ? kp.name : kp.stageType;
                    list.Add(new StageBoundaryInfo
                    {
                        stageName = sName,
                        startFrame = Mathf.Clamp(kp.frameIndex, 0, maxF),
                        endFrame = Mathf.Clamp(kp.frameIndex, 0, maxF),
                        sourceSide = primarySide
                    });
                }
            }

            list.Sort((a, b) => a.startFrame.CompareTo(b.startFrame));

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

        public void EnsureStagesDetected()
        {
            if (hasDetectedStages) return;

            bool hasCoach = coachFrames != null && coachFrames.Count >= 10;
            bool hasTrainee = traineeFrames != null && traineeFrames.Count >= 10;
            if (hasCoach || hasTrainee)
            {
                AutoDetectFourStagesInternal(triggeredByUserButton: false);
            }
        }

        /// <summary>
        /// Clears all auto-detected 4-stage color highlight blocks from the Split Screen timeline track.
        /// </summary>
        public void ClearTimelineStageHighlights()
        {
            if (traineeTimelineBar != null) traineeTimelineBar.ClearStageHighlights();
            if (coachTimelineBar != null) coachTimelineBar.ClearStageHighlights();

            if (timelineSlider == null) return;
            Transform bg = timelineSlider.transform.Find("Background");
            if (bg == null) return;

            Transform trackContainer = bg.Find("Stage_Highlights_Track");
            if (trackContainer == null) return;

            for (int i = trackContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = trackContainer.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        public void UpdateTimelineStageHighlights()
        {
            ClearTimelineStageHighlights();

            if (traineeTimelineBar != null)
            {
                bool traineeAuto = HandoffTraineeAutoDetected && traineeDetectionResult != null && traineeDetectionResult.success;
                int tCount = traineeFrames != null ? traineeFrames.Count : 0;
                traineeTimelineBar.SetStageHighlights(traineeAuto ? traineeDetectionResult : null, tCount);
            }
            if (coachTimelineBar != null)
            {
                bool coachAuto = HandoffCoachAutoDetected && coachDetectionResult != null && coachDetectionResult.success;
                int cCount = coachFrames != null ? coachFrames.Count : 0;
                coachTimelineBar.SetStageHighlights(coachAuto ? coachDetectionResult : null, cCount);
            }

            if (timelineSlider == null) return;
            Transform bg = timelineSlider.transform.Find("Background");
            if (bg == null) return;

            int totalF = GetMaxFrames();
            if (totalF <= 1) return;
            if (!hasUserAutoDetectedStages) return;

            var stages = GetDetectedStageBoundaries();
            if (stages == null || stages.Count == 0) return;

            Transform trackContainer = bg.Find("Stage_Highlights_Track");
            if (trackContainer == null)
            {
                GameObject tcGO = new GameObject("Stage_Highlights_Track", typeof(RectTransform));
                tcGO.transform.SetParent(bg, false);
                RectTransform tcRect = tcGO.GetComponent<RectTransform>();
                tcRect.anchorMin = Vector2.zero;
                tcRect.anchorMax = Vector2.one;
                tcRect.offsetMin = tcRect.offsetMax = Vector2.zero;
                trackContainer = tcGO.transform;
            }

            for (int i = 0; i < stages.Count; i++)
            {
                var stage = stages[i];
                float startNorm = Mathf.Clamp01((float)stage.startFrame / (totalF - 1));
                float endNorm = Mathf.Clamp01((float)stage.endFrame / (totalF - 1));
                if (endNorm <= startNorm) endNorm = Mathf.Clamp01(startNorm + 0.015f);

                Color stageColor = ModernUITheme.ResolveBlueTrack;
                if (stage.stageName.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0) stageColor = MotionStagesPrompt.ColorRun;
                else if (stage.stageName.IndexOf("Prep", StringComparison.OrdinalIgnoreCase) >= 0) stageColor = MotionStagesPrompt.ColorPreparation;
                else if (stage.stageName.IndexOf("Kick", StringComparison.OrdinalIgnoreCase) >= 0) stageColor = MotionStagesPrompt.ColorKick;
                else if (stage.stageName.IndexOf("Follow", StringComparison.OrdinalIgnoreCase) >= 0) stageColor = MotionStagesPrompt.ColorFollow;

                GameObject blockGO = new GameObject($"StageBlock_{stage.stageName}", typeof(RectTransform), typeof(Image));
                blockGO.transform.SetParent(trackContainer, false);
                RectTransform bRect = blockGO.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(startNorm, 0f);
                bRect.anchorMax = new Vector2(endNorm, 1f);
                bRect.offsetMin = bRect.offsetMax = Vector2.zero;

                Image bImg = blockGO.GetComponent<Image>();
                stageColor.a = 0.55f;
                bImg.color = stageColor;
                bImg.raycastTarget = false;
            }
        }

        public void EnsureStageControls()
        {
            Transform transportRow = bottomTimelineDeck != null ? bottomTimelineDeck.transform.Find("Transport_Row") : null;
            if (transportRow == null)
            {
                var trGO = GameObject.Find("Transport_Row");
                if (trGO != null) transportRow = trGO.transform;
            }

            Transform leftCluster = transportRow != null ? transportRow.Find("Left_TimecodeCluster") : null;
            if (leftCluster == null)
            {
                var lcGO = GameObject.Find("Left_TimecodeCluster");
                if (lcGO != null) leftCluster = lcGO.transform;
            }

            Transform centerCluster = transportRow != null ? transportRow.Find("Center_TransportCluster") : null;
            if (centerCluster == null)
            {
                var ccGO = GameObject.Find("Center_TransportCluster");
                if (ccGO != null) centerCluster = ccGO.transform;
            }

            // 1. Ensure autoDetectStagesButton in Left_TimecodeCluster
            if (autoDetectStagesButton == null && leftCluster != null)
            {
                Transform existing = leftCluster.Find("Btn_AutoDetectStages");
                if (existing != null)
                {
                    autoDetectStagesButton = existing.GetComponent<Button>();
                }
                else
                {
                    RectTransform lcRect = leftCluster.GetComponent<RectTransform>();
                    if (lcRect != null && lcRect.sizeDelta.x < 480f)
                    {
                        lcRect.sizeDelta = new Vector2(490f, 32f);
                    }

                    GameObject btnGO = new GameObject("Btn_AutoDetectStages", typeof(RectTransform), typeof(Image), typeof(Button));
                    btnGO.transform.SetParent(leftCluster, false);
                    RectTransform rt = btnGO.GetComponent<RectTransform>();
                    rt.sizeDelta = new Vector2(120f, 26f);

                    Image img = btnGO.GetComponent<Image>();
                    img.color = new Color(0.12f, 0.42f, 0.52f, 1f);
                    ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.TextAccentCyan);

                    Button btn = btnGO.GetComponent<Button>();
                    var nav = btn.navigation;
                    nav.mode = Navigation.Mode.None;
                    btn.navigation = nav;

                    GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    textGO.transform.SetParent(btnGO.transform, false);
                    RectTransform tr = textGO.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                    tr.offsetMin = tr.offsetMax = Vector2.zero;
                    TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
                    tmp.text = "AUTO DETECT";
                    tmp.fontSize = 11;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.color = Color.white;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.raycastTarget = false;

                    autoDetectStagesButton = btn;
                }
            }

            if (autoDetectStagesButton != null)
            {
                autoDetectStagesButton.onClick.RemoveAllListeners();
                autoDetectStagesButton.onClick.AddListener(AutoDetectFourStages);
                TooltipTrigger.SetTooltip(autoDetectStagesButton,
                    "<b>Auto Detect 4 Motion Stages</b>\nBiomechanically detects all 4 motion stages for Coach & Trainee simultaneously:\n• 🔴 <color=#FF5555><b>Run-Up</b></color>\n• 🟡 <color=#FFD13B><b>Preparation</b></color>\n• 🟢 <color=#33E066><b>Kick</b></color>\n• 🔵 <color=#60A5FA><b>Follow-Through</b></color>\nDisplays synchronized stage badges and boundaries.");
            }

            // 2. Ensure JumpInButton, PrevStageButton, NextStageButton, JumpOutButton in Center_TransportCluster
            if (centerCluster != null)
            {
                RectTransform ccRect = centerCluster.GetComponent<RectTransform>();
                if (ccRect != null && ccRect.sizeDelta.x < 780f)
                {
                    ccRect.sizeDelta = new Vector2(790f, 32f);
                }

                if (jumpInButton == null)
                {
                    Transform existing = centerCluster.Find("Btn_JumpIn");
                    if (existing != null) jumpInButton = existing.GetComponent<Button>();
                    else
                    {
                        GameObject jiGO = CreateRuntimeButton("Btn_JumpIn", "|◀", centerCluster, new Vector2(36f, 30f), ModernUITheme.ResolveCardBg);
                        jumpInButton = jiGO.GetComponent<Button>();
                        if (stepBackButton != null)
                        {
                            jiGO.transform.SetSiblingIndex(stepBackButton.transform.GetSiblingIndex());
                        }
                    }
                }
                if (jumpInButton != null)
                {
                    jumpInButton.onClick.RemoveAllListeners();
                    jumpInButton.onClick.AddListener(() => ScrubToFrame(0));
                    TooltipTrigger.SetTooltip(jumpInButton, "<b>First Frame (Home)</b>\nJump playhead to first frame.");
                }

                if (prevStageButton == null)
                {
                    Transform existing = centerCluster.Find("Btn_PrevStage");
                    if (existing != null) prevStageButton = existing.GetComponent<Button>();
                    else
                    {
                        GameObject psGO = CreateRuntimeStageButton("Btn_PrevStage", false, centerCluster, new Vector2(38f, 30f));
                        prevStageButton = psGO.GetComponent<Button>();
                        if (stepBackButton != null)
                        {
                            psGO.transform.SetSiblingIndex(stepBackButton.transform.GetSiblingIndex());
                        }
                    }
                }
                if (prevStageButton != null)
                {
                    prevStageButton.onClick.RemoveAllListeners();
                    prevStageButton.onClick.AddListener(JumpToPrevStage);
                    TooltipTrigger.SetTooltip(prevStageButton, "<b>Previous Stage Motion (Page Up / Shift+Left)</b>\nJumps backward to the first frame of the previous detected stage motion (Run, Preparation, Kick, Follow-Through).");
                }

                if (nextStageButton == null)
                {
                    Transform existing = centerCluster.Find("Btn_NextStage");
                    if (existing != null) nextStageButton = existing.GetComponent<Button>();
                    else
                    {
                        GameObject nsGO = CreateRuntimeStageButton("Btn_NextStage", true, centerCluster, new Vector2(38f, 30f));
                        nextStageButton = nsGO.GetComponent<Button>();
                        if (stepForwardButton != null)
                        {
                            nsGO.transform.SetSiblingIndex(stepForwardButton.transform.GetSiblingIndex() + 1);
                        }
                    }
                }
                if (nextStageButton != null)
                {
                    nextStageButton.onClick.RemoveAllListeners();
                    nextStageButton.onClick.AddListener(JumpToNextStage);
                    TooltipTrigger.SetTooltip(nextStageButton, "<b>Next Stage Motion (Page Down / Shift+Right)</b>\nJumps forward to the first frame of the next detected stage motion (Run, Preparation, Kick, Follow-Through).");
                }

                if (jumpOutButton == null)
                {
                    Transform existing = centerCluster.Find("Btn_JumpOut");
                    if (existing != null) jumpOutButton = existing.GetComponent<Button>();
                    else
                    {
                        GameObject joGO = CreateRuntimeButton("Btn_JumpOut", "▶|", centerCluster, new Vector2(36f, 30f), ModernUITheme.ResolveCardBg);
                        jumpOutButton = joGO.GetComponent<Button>();
                        if (nextStageButton != null)
                        {
                            joGO.transform.SetSiblingIndex(nextStageButton.transform.GetSiblingIndex() + 1);
                        }
                    }
                }
                if (jumpOutButton != null)
                {
                    jumpOutButton.onClick.RemoveAllListeners();
                    jumpOutButton.onClick.AddListener(() => ScrubToFrame(Mathf.Max(0, GetMaxFrames() - 1)));
                    TooltipTrigger.SetTooltip(jumpOutButton, "<b>Last Frame (End)</b>\nJump playhead to final frame.");
                }

                if (stepBackButton != null)
                {
                    var tmp = stepBackButton.GetComponentInChildren<TextMeshProUGUI>();
                    if (tmp != null && tmp.text == "|◀") tmp.text = "◀ 1f";
                    TooltipTrigger.SetTooltip(stepBackButton, "<b>Step Backward (Left Arrow)</b>\nSteps backward 1 frame.");
                }
                if (stepForwardButton != null)
                {
                    var tmp = stepForwardButton.GetComponentInChildren<TextMeshProUGUI>();
                    if (tmp != null && tmp.text == "▶|") tmp.text = "1f ▶";
                    TooltipTrigger.SetTooltip(stepForwardButton, "<b>Step Forward (Right Arrow)</b>\nSteps forward 1 frame.");
                }
            }
        }

        private GameObject CreateRuntimeStageButton(string name, bool isForward, Transform parent, Vector2 size)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            img.color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.ResolveBorder);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(btnGO.transform, false);
            RectTransform iRect = iconGO.GetComponent<RectTransform>();
            iRect.anchorMin = iRect.anchorMax = iRect.pivot = new Vector2(0.5f, 0.5f);
            iRect.anchoredPosition = Vector2.zero;
            iRect.sizeDelta = new Vector2(20f, 24f);

            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = isForward ? ModernUITheme.GetVectorMotionStageNextSprite() : ModernUITheme.GetVectorMotionStagePrevSprite();
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            return btnGO;
        }

        private GameObject CreateRuntimeButton(string name, string label, Transform parent, Vector2 size, Color bgColor)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.ResolveBorder);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(btnGO.transform, false);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 11;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btnGO;
        }

        #endregion

        public void SetSpeed(float speed)
        {
            playbackSpeed = speed;
            HighlightSpeedButton(speed);
            ShowStatus($"Playback Speed: {speed:0.##}x", Color.white);
        }

        private void HighlightSpeedButton(float speed)
        {
            SetBtnColor(speedQuarterBtn, Mathf.Approximately(speed, 0.25f));
            SetBtnColor(speedHalfBtn, Mathf.Approximately(speed, 0.5f));
            SetBtnColor(speedNormalBtn, Mathf.Approximately(speed, 1.0f));
            SetBtnColor(speedDoubleBtn, Mathf.Approximately(speed, 2.0f));
        }

        private void SetBtnColor(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = active ? ModernUITheme.BtnTraineeActive : ModernUITheme.ResolveCardBg;
            }
        }

        public int CoachFrameOffset => coachFrameOffset;

        public void AdjustCoachOffset(int delta)
        {
            SetCoachOffset(coachFrameOffset + delta);
        }

        public void SetCoachOffset(int newOffset)
        {
            coachFrameOffset = Mathf.Clamp(newOffset, -180, 180);
            if (offsetText != null)
            {
                offsetText.text = $"SYNC OFFSET: {(coachFrameOffset >= 0 ? "+" : "")}{coachFrameOffset}f";
            }
            ApplyCurrentPoses();
            UpdateTimelineUI();
        }

        private void ApplyCurrentPoses()
        {
            // 1. Pose Trainee Avatar
            bool hasTrainee = traineeFrames != null && traineeFrames.Count > 0;
            SetAvatarVisibility(false, hasTrainee);
            if (hasTrainee && traineeAnimator != null)
            {
                int safeIdx = Mathf.Clamp(currentFrame, 0, traineeFrames.Count - 1);
                ApplyFrameToAvatar(traineeFrames[safeIdx], traineeAnimator);
            }

            // 2. Pose Coach Avatar (incorporating sync offset)
            bool hasCoach = coachFrames != null && coachFrames.Count > 0;
            SetAvatarVisibility(true, hasCoach);
            if (hasCoach && coachAnimator != null)
            {
                int safeIdx = Mathf.Clamp(currentFrame + coachFrameOffset, 0, coachFrames.Count - 1);
                ApplyFrameToAvatar(coachFrames[safeIdx], coachAnimator);
            }

            UpdateHeadReferenceLine();
        }

        private void ApplyFrameToAvatar(KinematicRingBuffer.FrameData frame, Animator anim)
        {
            if (frame == null || anim == null) return;

            // Ensure humanoid avatar rig is properly bound
            EnsureHumanoidAvatar(anim);

            // Ensure animator is disabled during frame manual scrubbing so Mecanim doesn't overwrite bone transforms
            if (anim.enabled) anim.enabled = false;

            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            bool parentIsZUp = hips != null && hips.parent != null && Mathf.Abs(Vector3.Dot(hips.parent.up, Vector3.forward)) > 0.8f;
            bool isSyntheticYUpFrame = false;

            if (hips != null)
            {
                if (frame.hipPosition != Vector3.zero)
                {
                    // Detect procedural/synthetic Y-up frames (e.g. GenerateDemoClip) applied onto a Z-up CC_Base_BoneRoot parent
                    Quaternion rawHipRot = Quaternion.identity;
                    bool hasHipRot = frame.boneRotations != null && frame.boneRotations.TryGetValue(HumanBodyBones.Hips, out rawHipRot);
                    if (parentIsZUp && Mathf.Abs(frame.hipPosition.z) < 0.05f && frame.hipPosition.y > 0.5f &&
                        (!hasHipRot || Quaternion.Angle(rawHipRot, Quaternion.identity) < 45f))
                    {
                        isSyntheticYUpFrame = true;
                        hips.localPosition = new Vector3(frame.hipPosition.x, -frame.hipPosition.z, frame.hipPosition.y);
                    }
                    else
                    {
                        hips.localPosition = frame.hipPosition;
                    }
                }
                else
                {
                    // Reset hips to rest height when frame has no explicit hipPosition so ground contact offsets do not accumulate across frames
                    hips.localPosition = parentIsZUp ? new Vector3(0f, 0f, 0.96356f) : new Vector3(0f, 0.95f, 0f);
                }
            }

            if (frame.boneRotations != null)
            {
                foreach (var kvp in frame.boneRotations)
                {
                    Transform bone = anim.GetBoneTransform(kvp.Key);
                    if (bone != null)
                    {
                        if (kvp.Key == HumanBodyBones.Hips && isSyntheticYUpFrame)
                        {
                            bone.localRotation = Quaternion.Euler(90f, 0f, 0f) * kvp.Value;
                        }
                        else
                        {
                            bone.localRotation = kvp.Value;
                        }
                    }
                }
            }

            if (hips != null)
            {
                // Normalize hips world position relative to the studio avatar root ((20, 0, 0) for Coach, (-20, 0, 0) for Trainee)
                // so large root-motion offsets or local axis swaps never move the character outside the camera frustum.
                Vector3 rootWorldPos = anim.transform.position;
                float scaleY = Mathf.Max(0.1f, anim.transform.lossyScale.y);
                Vector3 worldHip = hips.position;

                float dx = worldHip.x - rootWorldPos.x;
                float dz = worldHip.z - rootWorldPos.z;
                if (Mathf.Abs(dx) > 0.8f || Mathf.Abs(dz) > 0.8f)
                {
                    worldHip.x = rootWorldPos.x + Mathf.Clamp(dx, -0.5f, 0.5f);
                    worldHip.z = rootWorldPos.z + Mathf.Clamp(dz, -0.5f, 0.5f);
                }

                float relY = worldHip.y - rootWorldPos.y;
                if (relY < 0.35f * scaleY || relY > 1.45f * scaleY)
                {
                    worldHip.y = rootWorldPos.y + (0.96f * scaleY);
                }
                hips.position = worldHip;

                // Ground floor contact protection: elevate hips in world space so feet do not clip below turf platform.
                Transform leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                Transform leftToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                Transform rightToes = anim.GetBoneTransform(HumanBodyBones.RightToes);

                float footOffset = 0.08f * scaleY;
                float toeOffset = 0.025f * scaleY;

                float lowestContact = float.MaxValue;
                if (leftFoot != null) lowestContact = Mathf.Min(lowestContact, leftFoot.position.y - footOffset);
                if (rightFoot != null) lowestContact = Mathf.Min(lowestContact, rightFoot.position.y - footOffset);
                if (leftToes != null) lowestContact = Mathf.Min(lowestContact, leftToes.position.y - toeOffset);
                if (rightToes != null) lowestContact = Mathf.Min(lowestContact, rightToes.position.y - toeOffset);

                float floorTargetY = rootWorldPos.y + 0.005f;
                if (lowestContact < floorTargetY && lowestContact > rootWorldPos.y - 10f)
                {
                    float penetration = floorTargetY - lowestContact;
                    hips.position += Vector3.up * penetration;
                }
                else if (lowestContact < float.MaxValue && lowestContact > rootWorldPos.y + 0.45f * scaleY)
                {
                    // Prevent character from floating high above the studio floor due to uncalibrated hip Y
                    float excessFloat = lowestContact - floorTargetY;
                    hips.position -= Vector3.up * excessFloat;
                }
            }
        }

        #endregion

        #region UI Updates

        private void RefreshTimelineMaxRange()
        {
            if (traineeTimelineBar != null)
            {
                traineeTimelineBar.SetClipInfo(currentTraineeClip, traineeFrames);
            }
            if (coachTimelineBar != null)
            {
                coachTimelineBar.SetClipInfo(currentCoachClip, coachFrames);
            }

            int maxFrames = GetMaxFrames();
            if (timelineSlider != null && (traineeTimelineBar == null || timelineSlider != traineeTimelineBar.SliderComponent))
            {
                timelineSlider.minValue = 0;
                timelineSlider.maxValue = Mathf.Max(0, maxFrames - 1);
                timelineSlider.interactable = maxFrames > 0;
            }
        }

        private void UpdateTimelineUI()
        {
            int maxFrames = GetMaxFrames();
            if (timelineSlider != null &&
                (traineeTimelineBar == null || timelineSlider != traineeTimelineBar.SliderComponent) &&
                !Mathf.Approximately(timelineSlider.value, currentFrame))
            {
                timelineSlider.SetValueWithoutNotify(currentFrame);
            }

            int tCount = traineeFrames != null ? traineeFrames.Count : 0;
            int tPlayhead = tCount > 0 ? Mathf.Clamp(currentFrame, 0, tCount - 1) : 0;
            if (traineeTimelineBar != null)
            {
                traineeTimelineBar.SetPlayheadFrame(tPlayhead);
            }

            int cCount = coachFrames != null ? coachFrames.Count : 0;
            int cPlayhead = cCount > 0 ? Mathf.Clamp(currentFrame + coachFrameOffset, 0, cCount - 1) : 0;
            if (coachTimelineBar != null)
            {
                coachTimelineBar.SetPlayheadFrame(cPlayhead);
            }

            float fps = (currentCoachClip?.metadata?.fps > 0) ? currentCoachClip.metadata.fps : ((currentTraineeClip?.metadata?.fps > 0) ? currentTraineeClip.metadata.fps : 60f);
            float totalSecs = (maxFrames > 0) ? (float)currentFrame / fps : 0f;
            int hrs = (int)(totalSecs / 3600f);
            int mins = (int)((totalSecs % 3600f) / 60f);
            int secs = (int)(totalSecs % 60f);
            int subFrames = (int)((totalSecs - Mathf.Floor(totalSecs)) * fps);

            if (timecodeText != null)
            {
                timecodeText.text = $"{hrs:00}:{mins:00}:{secs:00}:{subFrames:00}";
            }

            if (frameCounterText != null)
            {
                frameCounterText.text = (maxFrames > 0) ? $"FRAME: {currentFrame + 1:000} / {maxFrames:000}" : "FRAME: 000 / 000";
            }

            if (coachFramesText != null)
            {
                int cActive = cCount > 0 ? cPlayhead + 1 : 0;
                coachFramesText.text = $"Frame {cActive}/{cCount}";
            }

            if (traineeFramesText != null)
            {
                int tActive = tCount > 0 ? tPlayhead + 1 : 0;
                traineeFramesText.text = $"Frame {tActive}/{tCount}";
            }
        }

        public void UpdateAllUI()
        {
            RefreshTimelineMaxRange();
            UpdateTimelineUI();
            HighlightSpeedButton(playbackSpeed);
            UpdatePromptVisibility();

            bool hasCoach = coachFrames != null && coachFrames.Count > 0;
            bool hasTrainee = traineeFrames != null && traineeFrames.Count > 0;

            // Coach Viewport Readouts
            if (coachTitleText != null)
            {
                string title = hasCoach ? (currentCoachClip?.metadata?.title ?? "Coach Motion") : "<color=#94A3B8>No Motion Loaded</color>";
                coachTitleText.text = $"<b>COACH:</b> {title}";
            }
            if (coachAthleteText != null)
            {
                string name = hasCoach ? (currentCoachClip?.metadata?.coachName ?? currentCoachClip?.metadata?.athleteName ?? "Coach Standard") : "<color=#FBBF24>Awaiting .lsc file</color>";
                coachAthleteText.text = $"Profile: {name}";
            }

            // Trainee Viewport Readouts
            if (traineeTitleText != null)
            {
                string title = hasTrainee ? (currentTraineeClip?.metadata?.title ?? "Trainee Attempt") : "<color=#94A3B8>No Motion Loaded</color>";
                traineeTitleText.text = $"<b>TRAINEE:</b> {title}";
            }
            if (traineeAthleteText != null)
            {
                string name = hasTrainee ? (currentTraineeClip?.metadata?.athleteName ?? "Athlete Attempt") : "<color=#38BDF8>Awaiting .lsc file</color>";
                traineeAthleteText.text = $"Profile: {name}";
            }

            if (offsetText != null)
            {
                offsetText.text = $"SYNC OFFSET: {(coachFrameOffset >= 0 ? "+" : "")}{coachFrameOffset}f";
            }

            UpdateHeightUI();
            UpdateHeadReferenceLine();
            if (hasUserAutoDetectedStages) UpdateTimelineStageHighlights();
            else ClearTimelineStageHighlights();
        }

        public void ShowStatus(string message, Color color)
        {
            if (statusBannerText == null) return;
            statusBannerText.text = message;
            statusBannerText.color = color;

            if (statusBannerRoutine != null) StopCoroutine(statusBannerRoutine);
            statusBannerRoutine = StartCoroutine(FadeStatusRoutine());
        }

        private IEnumerator FadeStatusRoutine()
        {
            yield return new WaitForSeconds(4f);
            if (statusBannerText != null)
            {
                statusBannerText.text = "Left: Trainee | Right: Coach • Drag mouse on either screen to orbit";
                statusBannerText.color = ModernUITheme.TextSecondary;
            }
        }

        #endregion

        #region Active Screen Selection & Highlights

        /// <summary>
        /// Selects either Trainee or Coach as the active focus target and updates visual frames, cards, and session handoff.
        /// </summary>
        public void SetActiveTargetSide(SplitScreenTargetSide side, bool showNotification = true)
        {
            lastClickedSide = side;
            HandoffActiveMode = (side == SplitScreenTargetSide.Coach) ? "Coach" : "Trainee";
            PlayerPrefs.SetString(PREF_KEY_SPLITSCREEN_ACTIVE_TARGET, HandoffActiveMode);
            PlayerPrefs.Save();

            UpdateSelectionHighlightVisuals();
            if (hasUserAutoDetectedStages) UpdateTimelineStageHighlights();
            else ClearTimelineStageHighlights();

            if (showNotification)
            {
                if (side == SplitScreenTargetSide.Coach)
                {
                    ShowStatus("Focused: COACH BENCHMARK · Coach motion will be imported back to studio upon return", ModernUITheme.TextAccentGold);
                }
                else
                {
                    ShowStatus("Focused: TRAINEE ATTEMPT · Trainee motion will be imported back to studio upon return", ModernUITheme.TextAccentCyan);
                }
            }
        }

        /// <summary>
        /// Synchronizes the glowing viewport frames and InfoCard outlines with the active selected target side,
        /// dynamically expanding the Trainee and Coach badge boxes to fit "[SELECTED]".
        /// </summary>
        public void UpdateSelectionHighlightVisuals()
        {
            EnsureSelectionHighlightUI();
            CleanupAvatarSelectionHighlights();

            bool isCoach = (lastClickedSide == SplitScreenTargetSide.Coach);

            if (coachSelectionFrame != null)
            {
                coachSelectionFrame.SetActive(isCoach);
            }
            if (traineeSelectionFrame != null)
            {
                traineeSelectionFrame.SetActive(!isCoach);
            }

            // Update Trainee InfoCard outline and badge
            UpdateInfoCardBadge(
                cardName: "Trainee_InfoCard",
                hudGO: traineeHUD,
                badgeFallback: traineeIndicatorBadge,
                isSelected: !isCoach,
                selectedText: "● TRAINEE (SELECTED)",
                unselectedText: "● TRAINEE VIEW",
                accentColor: ModernUITheme.TextAccentCyan,
                defaultSelectedWidth: 165f,
                defaultUnselectedWidth: 120f
            );

            // Update Coach InfoCard outline and badge
            UpdateInfoCardBadge(
                cardName: "Coach_InfoCard",
                hudGO: coachHUD,
                badgeFallback: coachIndicatorBadge,
                isSelected: isCoach,
                selectedText: "★ COACH (SELECTED)",
                unselectedText: "★ COACH VIEW",
                accentColor: ModernUITheme.TextAccentGold,
                defaultSelectedWidth: 155f,
                defaultUnselectedWidth: 110f
            );
        }

        private void UpdateInfoCardBadge(
            string cardName,
            GameObject hudGO,
            Image badgeFallback,
            bool isSelected,
            string selectedText,
            string unselectedText,
            Color accentColor,
            float defaultSelectedWidth,
            float defaultUnselectedWidth)
        {
            Transform card = hudGO != null ? hudGO.transform.Find(cardName) : null;
            if (card == null)
            {
                var go = GameObject.Find(cardName);
                if (go != null) card = go.transform;
            }
            if (card != null)
            {
                ModernUITheme.ApplyCardOutline(card.gameObject, isSelected ? accentColor : ModernUITheme.ResolveBorder);
            }

            Transform badgeTransform = null;
            if (card != null)
            {
                badgeTransform = card.Find(badgeFallback != null ? badgeFallback.gameObject.name : (cardName.Contains("Trainee") ? "Badge_Trainee" : "Badge_Coach"));
            }
            if (badgeTransform == null && badgeFallback != null)
            {
                badgeTransform = badgeFallback.transform;
            }
            if (badgeTransform == null)
            {
                var go = GameObject.Find(cardName.Contains("Trainee") ? "Badge_Trainee" : "Badge_Coach");
                if (go != null) badgeTransform = go.transform;
            }

            if (badgeTransform != null)
            {
                var tmp = badgeTransform.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.enableWordWrapping = false;
                    tmp.overflowMode = TextOverflowModes.Overflow;
                    tmp.text = isSelected ? selectedText : unselectedText;
                    tmp.ForceMeshUpdate();

                    float textW = tmp.preferredWidth;
                    float targetW = isSelected
                        ? Mathf.Max(defaultSelectedWidth, Mathf.Ceil(textW + 20f))
                        : Mathf.Max(defaultUnselectedWidth, Mathf.Ceil(textW + 18f));

                    RectTransform bRect = badgeTransform.GetComponent<RectTransform>();
                    if (bRect != null)
                    {
                        bRect.sizeDelta = new Vector2(targetW, 22f);
                    }
                }
            }
        }

        /// <summary>
        /// Detects user mouse clicks on either Coach or Trainee (3D character models, UI info cards, or viewport halves)
        /// and triggers complete visual highlights (3D ground ring, highlight light, 2D viewport frame, and InfoCard).
        /// Left-click only (mouse button 0); right-clicks (mouse button 1) are reserved for camera panning.
        /// </summary>
        private void DetectScreenClicks()
        {
            // If onboarding tutorial is active, allow tutorial to handle clicks
            if (tutorialController != null && tutorialController.isTutorialActive) return;

            // Left-click only for screen and character selection
            if (!Input.GetMouseButtonDown(0)) return;

            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }

            Vector2 mousePos = Input.mousePosition;
            float screenW = Mathf.Max(1f, Screen.width);
            float screenH = Mathf.Max(1f, Screen.height);
            float normX = mousePos.x / screenW;
            float normY = mousePos.y / screenH;

            // Ignore clicks strictly inside top navbar (top 44px) or bottom timeline deck
            float topNorm = 44f / screenH;
            float bottomNorm = BottomTimelineDeckHeight / screenH;
            if (normY < bottomNorm || normY > (1f - topNorm))
            {
                return;
            }

            // Check if clicking on UI elements
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                var ped = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                {
                    position = mousePos
                };
                var results = new List<UnityEngine.EventSystems.RaycastResult>();
                UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, results);

                foreach (var res in results)
                {
                    if (res.gameObject == null) continue;

                    string goName = res.gameObject.name;

                    // If user clicked on a Coach card, badge, or title, select Coach
                    if (goName.Contains("Coach") && (goName.Contains("Card") || goName.Contains("Badge") || goName.Contains("Title") || goName.Contains("Athlete") || goName.Contains("Frames")))
                    {
                        SetActiveTargetSide(SplitScreenTargetSide.Coach, showNotification: true);
                        return;
                    }

                    // If user clicked on a Trainee card, badge, or title, select Trainee
                    if (goName.Contains("Trainee") && (goName.Contains("Card") || goName.Contains("Badge") || goName.Contains("Title") || goName.Contains("Athlete") || goName.Contains("Frames")))
                    {
                        SetActiveTargetSide(SplitScreenTargetSide.Trainee, showNotification: true);
                        return;
                    }

                    // If user clicked an interactive control (Button, Slider, Toggle), let uGUI handle it
                    var btn = res.gameObject.GetComponentInParent<UnityEngine.UI.Button>();
                    var sld = res.gameObject.GetComponentInParent<UnityEngine.UI.Slider>();
                    var tgl = res.gameObject.GetComponentInParent<UnityEngine.UI.Toggle>();
                    if (btn != null || sld != null || tgl != null)
                    {
                        return;
                    }
                }
            }

            // 3D Avatar Raycast Click Detection
            // Left half renders Trainee Camera; Right half renders Coach Camera
            if (normX < 0.5f && traineeCamera != null)
            {
                Ray ray = traineeCamera.ScreenPointToRay(mousePos);
                if (Physics.Raycast(ray, out RaycastHit hit, 100f, GetCameraCullingMask(isCoach: false)))
                {
                    if (traineeAvatarRoot != null && IsChildOf(hit.transform, traineeAvatarRoot.transform))
                    {
                        SetActiveTargetSide(SplitScreenTargetSide.Trainee, showNotification: true);
                        return;
                    }
                }
            }
            else if (normX >= 0.5f && coachCamera != null)
            {
                Ray ray = coachCamera.ScreenPointToRay(mousePos);
                if (Physics.Raycast(ray, out RaycastHit hit, 100f, GetCameraCullingMask(isCoach: true)))
                {
                    if (coachAvatarRoot != null && IsChildOf(hit.transform, coachAvatarRoot.transform))
                    {
                        SetActiveTargetSide(SplitScreenTargetSide.Coach, showNotification: true);
                        return;
                    }
                }
            }

            // Viewport half fallback selection
            SplitScreenTargetSide clickedSide = (normX >= 0.5f) ? SplitScreenTargetSide.Coach : SplitScreenTargetSide.Trainee;
            SetActiveTargetSide(clickedSide, showNotification: true);
        }

        /// <summary>
        /// Guarantees that the Viewport Selection Highlight Frames and Click Ping Overlay exist on the canvas.
        /// </summary>
        public void EnsureSelectionHighlightUI()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                var cGO = GameObject.Find("Canvas");
                if (cGO != null) canvas = cGO.GetComponent<Canvas>();
            }
            if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            // 1. Trainee Selection Frame (Left Half)
            if (traineeSelectionFrame == null)
            {
                Transform existing = canvas.transform.Find("Trainee_Selection_Frame");
                if (existing != null)
                {
                    traineeSelectionFrame = existing.gameObject;
                }
                else
                {
                    traineeSelectionFrame = CreateSelectionHighlightFrame(
                        "Trainee_Selection_Frame",
                        canvas.transform,
                        new Vector2(0f, 0f),
                        new Vector2(0.5f, 1f),
                        new Vector2(4f, BottomTimelineDeckHeight + 1f),
                        new Vector2(-2f, isUIHidden ? 0f : -44f),
                        ModernUITheme.TextAccentCyan
                    );
                    int divIdx = centerDivider != null ? centerDivider.transform.GetSiblingIndex() + 1 : 1;
                    traineeSelectionFrame.transform.SetSiblingIndex(divIdx);
                }
            }

            // Remove legacy or stray Pill_ActiveTarget on Trainee frame if present
            if (traineeSelectionFrame != null)
            {
                Transform strayPill = traineeSelectionFrame.transform.Find("Pill_ActiveTarget");
                if (strayPill != null)
                {
                    if (Application.isPlaying) Destroy(strayPill.gameObject);
                    else DestroyImmediate(strayPill.gameObject);
                }
            }

            // 2. Coach Selection Frame (Right Half)
            if (coachSelectionFrame == null)
            {
                Transform existing = canvas.transform.Find("Coach_Selection_Frame");
                if (existing != null)
                {
                    coachSelectionFrame = existing.gameObject;
                }
                else
                {
                    coachSelectionFrame = CreateSelectionHighlightFrame(
                        "Coach_Selection_Frame",
                        canvas.transform,
                        new Vector2(0.5f, 0f),
                        new Vector2(1f, 1f),
                        new Vector2(2f, BottomTimelineDeckHeight + 1f),
                        new Vector2(-4f, isUIHidden ? 0f : -44f),
                        ModernUITheme.TextAccentGold
                    );
                    int tIdx = traineeSelectionFrame != null ? traineeSelectionFrame.transform.GetSiblingIndex() + 1 : 2;
                    coachSelectionFrame.transform.SetSiblingIndex(tIdx);
                }
            }

            // Remove legacy or stray Pill_ActiveTarget on Coach frame if present
            if (coachSelectionFrame != null)
            {
                Transform strayPill = coachSelectionFrame.transform.Find("Pill_ActiveTarget");
                if (strayPill != null)
                {
                    if (Application.isPlaying) Destroy(strayPill.gameObject);
                    else DestroyImmediate(strayPill.gameObject);
                }
            }

            // 3. Destroy any legacy or stray Click_Ping_Overlay so no cursor square appears
            Transform strayPing = canvas.transform.Find("Click_Ping_Overlay");
            if (strayPing != null)
            {
                if (Application.isPlaying) Destroy(strayPing.gameObject);
                else DestroyImmediate(strayPing.gameObject);
            }
        }

        private static GameObject CreateSelectionHighlightFrame(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color accentColor)
        {
            GameObject frameGO = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            frameGO.transform.SetParent(parent, false);

            RectTransform rt = frameGO.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            CanvasGroup cg = frameGO.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            // 4 Border Edges
            CreateHighlightEdge("Edge_Top", frameGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 3f), Vector2.zero, accentColor);
            CreateHighlightEdge("Edge_Bottom", frameGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), Vector2.zero, accentColor);
            CreateHighlightEdge("Edge_Left", frameGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), Vector2.zero, accentColor);
            CreateHighlightEdge("Edge_Right", frameGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(3f, 0f), Vector2.zero, accentColor);

            // Glowing Halo Outer Edges (soft 10px)
            Color haloCol = new Color(accentColor.r, accentColor.g, accentColor.b, 0.22f);
            CreateHighlightEdge("Halo_Top", frameGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 10f), new Vector2(0f, -3f), haloCol);
            CreateHighlightEdge("Halo_Bottom", frameGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(0f, 3f), haloCol);
            CreateHighlightEdge("Halo_Left", frameGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(3f, 0f), haloCol);
            CreateHighlightEdge("Halo_Right", frameGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(10f, 0f), new Vector2(-3f, 0f), haloCol);

            return frameGO;
        }

        private static void CreateHighlightEdge(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 pos, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        /// <summary>
        /// Ensures that bone colliders exist on avatars so 3D raycasting responds accurately to character body clicks.
        /// </summary>
        public void EnsureAvatarColliders()
        {
            try
            {
                CharacterHitboxHelper.EnsureCharacterColliders();
            }
            catch { }

            if (coachAvatarRoot != null)
            {
                var existingCols = coachAvatarRoot.GetComponentsInChildren<Collider>();
                if (existingCols == null || existingCols.Length == 0)
                {
                    CapsuleCollider col = coachAvatarRoot.AddComponent<CapsuleCollider>();
                    col.center = new Vector3(0f, 0.9f, 0f);
                    col.height = 1.8f;
                    col.radius = 0.45f;
                }
                SetLayerRecursively(coachAvatarRoot, CoachStudioLayer);
            }

            if (traineeAvatarRoot != null)
            {
                var existingCols = traineeAvatarRoot.GetComponentsInChildren<Collider>();
                if (existingCols == null || existingCols.Length == 0)
                {
                    CapsuleCollider col = traineeAvatarRoot.AddComponent<CapsuleCollider>();
                    col.center = new Vector3(0f, 0.9f, 0f);
                    col.height = 1.8f;
                    col.radius = 0.45f;
                }
                SetLayerRecursively(traineeAvatarRoot, TraineeStudioLayer);
            }
        }

        /// <summary>
        /// Cleans up and destroys any legacy or stray 3D ground selection rings and avatar highlight lights.
        /// </summary>
        public void CleanupAvatarSelectionHighlights()
        {
            string[] cleanupNames = new string[] { "Selection_Ring_Trainee", "Selection_Ring_Coach", "Light_TraineeHighlight", "Light_CoachHighlight" };
            foreach (var cName in cleanupNames)
            {
                var go = GameObject.Find(cName);
                if (go != null)
                {
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
        }

        private static bool IsChildOf(Transform candidate, Transform root)
        {
            if (candidate == null || root == null) return false;
            Transform curr = candidate;
            while (curr != null)
            {
                if (curr == root) return true;
                curr = curr.parent;
            }
            return false;
        }

        #endregion

        #region Camera Navigation

        public void ToggleSyncCameras()
        {
            isCamerasSynced = !isCamerasSynced;
            if (traineeOrbitCam != null) traineeOrbitCam.syncWithLinkedCamera = isCamerasSynced;
            if (coachOrbitCam != null) coachOrbitCam.syncWithLinkedCamera = isCamerasSynced;

            if (syncCamerasButtonText != null)
            {
                syncCamerasButtonText.text = isCamerasSynced ? "SYNC CAMERAS: ON" : "SYNC CAMERAS: OFF";
            }
            if (syncCamerasButton != null)
            {
                string icon = isCamerasSynced ? "icon_sync" : "icon_unsync";
                string label = isCamerasSynced ? "SYNC CAMERAS: ON" : "SYNC CAMERAS: OFF";
                Color col = isCamerasSynced ? ModernUITheme.TextAccentMint : ModernUITheme.TextSecondary;
                AttachOrUpdateButtonIcon(syncCamerasButton.gameObject, icon, col, label, col, 14f, 6f);
                syncCamerasButton.GetComponent<Image>().color = isCamerasSynced ? ModernUITheme.BtnSnapshot : ModernUITheme.ResolveCardBg;
            }

            ShowStatus(isCamerasSynced ? "Camera Orbit Sync: ENABLED" : "Camera Orbit Sync: INDEPENDENT", Color.yellow);
        }

        public void ResetBothCameras()
        {
            bool hasTrainee = traineeOrbitCam != null && traineeOrbitCam.HasMotionImported();
            bool hasCoach = coachOrbitCam != null && coachOrbitCam.HasMotionImported();
            if (!hasTrainee && !hasCoach)
            {
                if (traineeOrbitCam != null) traineeOrbitCam.SetPresetView(CameraViewPreset.Perspective, smooth: false);
                if (coachOrbitCam != null) coachOrbitCam.SetPresetView(CameraViewPreset.Perspective, smooth: false);
                if (!isResettingSession)
                {
                    ShowStatus("Cannot reset camera views: No motion clip imported.", ModernUITheme.BtnRecord);
                }
                return;
            }
            if (traineeOrbitCam != null && hasTrainee) traineeOrbitCam.SetPresetView(CameraViewPreset.Perspective, smooth: true);
            if (coachOrbitCam != null && hasCoach) coachOrbitCam.SetPresetView(CameraViewPreset.Perspective, smooth: true);
            ShowStatus("Camera views reset to 3/4 perspective.", Color.white);
        }

        public void FrameActiveCamera()
        {
            if (isCamerasSynced)
            {
                bool hasTrainee = traineeOrbitCam != null && traineeOrbitCam.HasMotionImported();
                bool hasCoach = coachOrbitCam != null && coachOrbitCam.HasMotionImported();
                if (!hasTrainee && !hasCoach)
                {
                    ShowStatus("Cannot frame cameras: No motion clip imported.", ModernUITheme.BtnRecord);
                    return;
                }
                if (hasTrainee) traineeOrbitCam.FrameCharacter(smooth: true);
                if (hasCoach) coachOrbitCam.FrameCharacter(smooth: true);
                ShowStatus("Camera views framed on athletes.", Color.white);
            }
            else
            {
                bool isCoach = lastClickedSide == SplitScreenTargetSide.Coach;
                if (isCoach && coachOrbitCam != null)
                {
                    if (!coachOrbitCam.HasMotionImported())
                    {
                        ShowStatus("Cannot frame Coach camera: No motion clip imported.", ModernUITheme.BtnRecord);
                        return;
                    }
                    coachOrbitCam.FrameCharacter(smooth: true);
                    ShowStatus("Coach camera view framed on athlete.", ModernUITheme.TextAccentGold);
                }
                else if (!isCoach && traineeOrbitCam != null)
                {
                    if (!traineeOrbitCam.HasMotionImported())
                    {
                        ShowStatus("Cannot frame Trainee camera: No motion clip imported.", ModernUITheme.BtnRecord);
                        return;
                    }
                    traineeOrbitCam.FrameCharacter(smooth: true);
                    ShowStatus("Trainee camera view framed on athlete.", ModernUITheme.TextAccentCyan);
                }
            }
        }

        public void SetSplitScreenCamerasPreset(CameraViewPreset preset)
        {
            if (isCamerasSynced)
            {
                bool hasTrainee = traineeOrbitCam != null && traineeOrbitCam.HasMotionImported();
                bool hasCoach = coachOrbitCam != null && coachOrbitCam.HasMotionImported();
                if (!hasTrainee && !hasCoach)
                {
                    ShowStatus("Cannot change camera view: No motion clip imported.", ModernUITheme.BtnRecord);
                    return;
                }
                if (hasTrainee) traineeOrbitCam.SetPresetView(preset, smooth: true);
                if (hasCoach) coachOrbitCam.SetPresetView(preset, smooth: true);
                ShowStatus($"Cameras Switched to {preset.ToString().ToUpper()} View", ModernUITheme.TextAccentCyan);
            }
            else
            {
                bool isCoach = lastClickedSide == SplitScreenTargetSide.Coach;
                if (isCoach && coachOrbitCam != null)
                {
                    if (!coachOrbitCam.HasMotionImported())
                    {
                        ShowStatus("Cannot change Coach camera view: No motion clip imported.", ModernUITheme.BtnRecord);
                        return;
                    }
                    coachOrbitCam.SetPresetView(preset, smooth: true);
                    ShowStatus($"Coach Camera Switched to {preset.ToString().ToUpper()} View", ModernUITheme.TextAccentGold);
                }
                else if (!isCoach && traineeOrbitCam != null)
                {
                    if (!traineeOrbitCam.HasMotionImported())
                    {
                        ShowStatus("Cannot change Trainee camera view: No motion clip imported.", ModernUITheme.BtnRecord);
                        return;
                    }
                    traineeOrbitCam.SetPresetView(preset, smooth: true);
                    ShowStatus($"Trainee Camera Switched to {preset.ToString().ToUpper()} View", ModernUITheme.TextAccentCyan);
                }
            }
        }

        /// <summary>
        /// Resets the active Split Screen session: stops playback, unloads both coach and trainee clips,
        /// resets timing offset back to 0, scrubs back to frame 0, restores default camera views,
        /// clears cross-scene handoff buffers, resets avatar poses to rest pose, hides models until motion is loaded,
        /// restores empty state prompts, and refreshes all timeline and status UI.
        /// </summary>
        public void ResetSession()
        {
            if (isResettingSession) return;
            isResettingSession = true;

            try
            {
                // 1. Stop playback
                Pause();

                // 2. Clear clips and runtime frames
                currentCoachClip = null;
                currentTraineeClip = null;
                if (coachFrames != null) coachFrames.Clear();
                if (traineeFrames != null) traineeFrames.Clear();

                // Clear stage detection
                coachDetectionResult = null;
                traineeDetectionResult = null;
                ActiveDetectionResult = null;
                ActiveClip = null;
                ClearAllAutoDetectHandoff();
                MotionStagesPrompt.Dismiss();
                ClearTimelineStageHighlights();

                // 3. Reset playback position and timing offset
                currentFrame = 0;
                floatFrameIndex = 0f;
                SetCoachOffset(0);

                // 4. Wipe cross-scene handoff buffers and player prefs
                ClearSessionHandoff();
                VideoEditorController.ClearActiveSessionHandoff();
                if (MotionFileManager.Instance != null)
                {
                    MotionFileManager.Instance.ResetSession();
                }

                // 5. Reset 3D character avatars to default rest pose and hide until motion is loaded
                if (coachAnimator != null) ResetAvatarPose(coachAnimator);
                if (traineeAnimator != null) ResetAvatarPose(traineeAnimator);
                SetAvatarVisibility(true, false);
                SetAvatarVisibility(false, false);

                // 6. Reset both cameras to default framing and disable camera sync
                if (isCamerasSynced)
                {
                    isCamerasSynced = false;
                    if (traineeOrbitCam != null) traineeOrbitCam.syncWithLinkedCamera = false;
                    if (coachOrbitCam != null) coachOrbitCam.syncWithLinkedCamera = false;
                    if (syncCamerasButtonText != null)
                    {
                        syncCamerasButtonText.text = "SYNC CAMERAS: OFF";
                    }
                    if (syncCamerasButton != null)
                    {
                        AttachOrUpdateButtonIcon(syncCamerasButton.gameObject, "icon_unsync", ModernUITheme.TextSecondary, "SYNC CAMERAS: OFF", ModernUITheme.TextSecondary, 14f, 6f);
                        syncCamerasButton.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
                    }
                }
                ResetBothCameras();

                // 7. Reset timeline scrubbers, thumbnails, timecode, and counters
                if (traineeThumbCoroutine != null) { StopCoroutine(traineeThumbCoroutine); traineeThumbCoroutine = null; }
                if (coachThumbCoroutine != null) { StopCoroutine(coachThumbCoroutine); coachThumbCoroutine = null; }
                if (traineeTimelineBar != null) traineeTimelineBar.ResetToEmpty();
                if (coachTimelineBar != null) coachTimelineBar.ResetToEmpty();

                if (timelineSlider != null)
                {
                    timelineSlider.minValue = 0;
                    timelineSlider.maxValue = 0;
                    timelineSlider.SetValueWithoutNotify(0);
                    timelineSlider.interactable = false;
                }
                if (timecodeText != null) timecodeText.text = "00:00:00:00";
                if (frameCounterText != null) frameCounterText.text = "FRAME: 000 / 000";
                if (offsetText != null) offsetText.text = "SYNC OFFSET: +0f";

                // 8. Restore empty prompts, update cards and all UI
                EnsureEmptyPromptsExist();
                UpdatePromptVisibility();
                UpdateAllUI();
                ShowStatus("Session reset. Both viewports cleared.", Color.green);
            }
            finally
            {
                isResettingSession = false;
            }
        }

        #endregion

        #region Scene Transition & Loading Screen

        private Coroutine returnRoutine;

        public void ReturnToMainScene()
        {
            // Stop active playback immediately
            Pause();

            // Persist any updated/loaded clips back into session handoff
            HandoffCoachClip = currentCoachClip;
            HandoffTraineeClip = currentTraineeClip;

            // Sync active mode and target strictly with whichever screen the user last clicked
            HandoffActiveMode = (lastClickedSide == SplitScreenTargetSide.Coach) ? "Coach" : "Trainee";
            PlayerPrefs.SetString(PREF_KEY_SPLITSCREEN_ACTIVE_TARGET, HandoffActiveMode);

            // Mark returning flag so Coach Screen (LeSoCo_v4.0.0) seamlessly resumes the session
            IsReturningFromSplitScreen = true;
            PlayerPrefs.SetInt(PREF_KEY_RETURNING_FROM_SPLITSCREEN, 1);
            PlayerPrefs.Save();

            // Synchronize with VideoEditorController session persistence
            VideoEditorController.SessionCoachClip = HandoffCoachClip;
            VideoEditorController.SessionCoachClipPath = (HandoffCoachClip != null) ? (HandoffCoachPath ?? "") : "";
            VideoEditorController.SessionTraineeClip = HandoffTraineeClip;
            VideoEditorController.SessionTraineeClipPath = (HandoffTraineeClip != null) ? (HandoffTraineePath ?? "") : "";

            VideoEditorController.SessionActiveMode = HandoffActiveMode;
            if (lastClickedSide == SplitScreenTargetSide.Coach)
            {
                VideoEditorController.ActiveSessionClip = HandoffCoachClip;
                VideoEditorController.ActiveSessionClipPath = (HandoffCoachClip != null) ? (HandoffCoachPath ?? "") : "";
                VideoEditorController.ActiveSessionClipSource = "Coach Standard";
            }
            else
            {
                VideoEditorController.ActiveSessionClip = HandoffTraineeClip;
                VideoEditorController.ActiveSessionClipPath = (HandoffTraineeClip != null) ? (HandoffTraineePath ?? "") : "";
                VideoEditorController.ActiveSessionClipSource = "Trainee Attempt";
            }

            string returnScene = PlayerPrefs.GetString(PREF_KEY_SPLITSCREEN_PREVIOUS_SCENE, mainSceneName);
            if (string.IsNullOrEmpty(returnScene)) returnScene = mainSceneName;

            if (returnRoutine != null) StopCoroutine(returnRoutine);
            returnRoutine = StartCoroutine(ReturnWithLoadingScreenRoutine(returnScene));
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
                loadingSceneTargetText.text = $"• Destination:  <b><color=#D97706>{sceneDisplayName}</color></b>";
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
                Debug.LogWarning($"[CoachTraineeSplitScreen] Scene '{targetScene}' not found in Build Settings. Loading scene index 0.");
                asyncOp = SceneManager.LoadSceneAsync(0);
            }

            if (asyncOp != null)
            {
                asyncOp.allowSceneActivation = false;
            }

            float elapsed = 0f;
            const float minLoadDuration = 1.35f; // Ensures player gets a clear, noticeable loading transition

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
                    if (displayProgress < 0.25f)
                    {
                        loadingStatusText.text = "Synchronizing coach & trainee motion kinematics...";
                    }
                    else if (displayProgress < 0.55f)
                    {
                        loadingStatusText.text = "Freeing split-screen dual viewports & buffers...";
                    }
                    else if (displayProgress < 0.85f)
                    {
                        loadingStatusText.text = "Restoring coach analysis studio & dockable panels...";
                    }
                    else
                    {
                        loadingStatusText.text = "Rebinding 3D trainee rig & mocopi sensor telemetry...";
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
            if (loadingStatusText != null) loadingStatusText.text = "Ready! Entering Coach UI...";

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

        public void EnsureLoadingScreenExists()
        {
            if (loadingScreenOverlay != null) return;

            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Transform existing = canvas.transform.Find("Loading_Screen_Overlay");
            if (existing != null)
            {
                loadingScreenOverlay = existing.gameObject;
                BindLoadingScreenReferences(existing);
                return;
            }

            BuildRuntimeLoadingScreen(canvas.transform);
        }

        public void BindLoadingScreenReferences(Transform overlayT)
        {
            if (overlayT == null) return;
            loadingCanvasGroup = overlayT.GetComponent<CanvasGroup>();
            Transform card = overlayT.Find("Loading_Card");
            Transform content = card != null ? card.Find("Content_Container") : overlayT;

            Transform topTrack = overlayT.Find("Top_Loading_Track");
            if (topTrack != null)
            {
                Transform topFill = topTrack.Find("Fill_TopBar");
                if (topFill != null) loadingTopFillBar = topFill.GetComponent<RectTransform>();
            }

            if (content != null)
            {
                Transform headerRow = content.Find("Header_Row");
                if (headerRow != null)
                {
                    Transform pct = headerRow.Find("Percent_Text");
                    if (pct != null) loadingPercentText = pct.GetComponent<TextMeshProUGUI>();
                }

                Transform target = content.Find("Target_Text");
                if (target != null) loadingSceneTargetText = target.GetComponent<TextMeshProUGUI>();

                Transform barBg = content.Find("Progress_Bar_Bg");
                if (barBg != null)
                {
                    Transform fill = barBg.Find("Fill");
                    if (fill != null) loadingFillBar = fill.GetComponent<RectTransform>();
                }

                Transform status = content.Find("Status_Text");
                if (status != null) loadingStatusText = status.GetComponent<TextMeshProUGUI>();
            }
        }

        public void BuildRuntimeLoadingScreen(Transform canvasT)
        {
            // 1. Root Overlay (Dimmed Ambient Scrim)
            GameObject overlayGO = new GameObject("Loading_Screen_Overlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            overlayGO.transform.SetParent(canvasT, false);
            RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
            ovRect.anchorMin = Vector2.zero; ovRect.anchorMax = Vector2.one;
            ovRect.offsetMin = ovRect.offsetMax = Vector2.zero;

            Image ovImg = overlayGO.GetComponent<Image>();
            ovImg.color = new Color(0.06f, 0.08f, 0.12f, 0.75f);
            ovImg.raycastTarget = true; // Blocks clicks behind while loading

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
            topFillGO.GetComponent<Image>().color = ModernUITheme.BtnCoachActive;
            loadingTopFillBar = tfRect;

            // 3. Central Modern Modal Card
            GameObject cardGO = new GameObject("Loading_Card", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
            cardGO.transform.SetParent(overlayGO.transform, false);
            RectTransform cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(460f, 138f);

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
            GameObject headerRow = new GameObject("Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerRow.transform.SetParent(contentGO.transform, false);
            var hle = headerRow.GetComponent<LayoutElement>();
            hle.minHeight = 24f; hle.preferredHeight = 24f; hle.flexibleHeight = 0f;

            var hhlg = headerRow.GetComponent<HorizontalLayoutGroup>();
            hhlg.childControlWidth = false; hhlg.childControlHeight = true;
            hhlg.childForceExpandWidth = false; hhlg.childForceExpandHeight = true;
            hhlg.childAlignment = TextAnchor.MiddleLeft;
            hhlg.spacing = 10f;

            // Title
            GameObject titleTextGO = new GameObject("Title_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleTextGO.transform.SetParent(headerRow.transform, false);
            var titleTMP = titleTextGO.GetComponent<TextMeshProUGUI>();
            titleTMP.text = "Returning to Coach UI";
            titleTMP.fontSize = 15;
            titleTMP.color = new Color(0.08f, 0.12f, 0.22f);
            titleTMP.fontStyle = FontStyles.Bold;
            titleTextGO.GetComponent<RectTransform>().sizeDelta = new Vector2(340f, 24f);

            // Percentage Readout
            GameObject pctGO = new GameObject("Percent_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            pctGO.transform.SetParent(headerRow.transform, false);
            pctGO.GetComponent<RectTransform>().sizeDelta = new Vector2(65f, 24f);
            var pctTMP = pctGO.GetComponent<TextMeshProUGUI>();
            pctTMP.text = "0%";
            pctTMP.fontSize = 13;
            pctTMP.color = ModernUITheme.BtnCoachActive;
            pctTMP.alignment = TextAlignmentOptions.Right;
            pctTMP.fontStyle = FontStyles.Bold;
            loadingPercentText = pctTMP;

            // Row 2: Destination Subtitle
            GameObject destText = new GameObject("Target_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            destText.transform.SetParent(contentGO.transform, false);
            var dle = destText.GetComponent<LayoutElement>();
            dle.minHeight = 18f; dle.preferredHeight = 18f; dle.flexibleHeight = 0f;
            var destTMP = destText.GetComponent<TextMeshProUGUI>();
            destTMP.text = "• Destination: Main Coach Session (LeSoCo v4.0.0)";
            destTMP.fontSize = 11;
            destTMP.color = new Color(0.40f, 0.48f, 0.60f);
            loadingSceneTargetText = destTMP;

            // Row 3: Progress Bar
            GameObject barBgGO = new GameObject("Progress_Bar_Bg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            barBgGO.transform.SetParent(contentGO.transform, false);
            RectTransform barBgRect = barBgGO.GetComponent<RectTransform>();
            barBgRect.sizeDelta = new Vector2(0f, 6f);
            var ble = barBgGO.GetComponent<LayoutElement>();
            ble.minHeight = 6f; ble.preferredHeight = 6f; ble.flexibleHeight = 0f;
            barBgGO.GetComponent<Image>().color = new Color(0.88f, 0.90f, 0.94f, 1f);

            GameObject fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGO.transform.SetParent(barBgGO.transform, false);
            RectTransform fRect = fillGO.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0f, 0f);
            fRect.anchorMax = new Vector2(0f, 1f);
            fRect.pivot = new Vector2(0f, 0.5f);
            fRect.offsetMin = fRect.offsetMax = Vector2.zero;
            fillGO.GetComponent<Image>().color = ModernUITheme.BtnCoachActive;
            loadingFillBar = fRect;

            // Row 4: Status updates
            GameObject statusGO = new GameObject("Status_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            statusGO.transform.SetParent(contentGO.transform, false);
            var sle = statusGO.GetComponent<LayoutElement>();
            sle.minHeight = 16f; sle.preferredHeight = 16f; sle.flexibleHeight = 0f;
            var statusTMP = statusGO.GetComponent<TextMeshProUGUI>();
            statusTMP.text = "Preparing session handoff...";
            statusTMP.fontSize = 10;
            statusTMP.color = new Color(0.48f, 0.55f, 0.66f);
            loadingStatusText = statusTMP;

            loadingScreenOverlay = overlayGO;
            loadingScreenOverlay.SetActive(false);
        }

        #endregion

        #region Auto-Binding

        public void AutoBindReferencesIfMissing()
        {
            // Background Clear Camera
            if (backgroundClearCamera == null)
            {
                var go = GameObject.Find("Background_Clear_Camera");
                if (go != null) backgroundClearCamera = go.GetComponent<Camera>();
            }

            // Viewport Cameras
            if (traineeCamera == null)
            {
                var go = GameObject.Find("Trainee_Camera");
                if (go != null) traineeCamera = go.GetComponent<Camera>();
            }
            if (coachCamera == null)
            {
                var go = GameObject.Find("Coach_Camera");
                if (go != null) coachCamera = go.GetComponent<Camera>();
            }
            if (traineeOrbitCam == null && traineeCamera != null)
            {
                traineeOrbitCam = traineeCamera.GetComponent<SplitScreenOrbitCamera>();
                if (traineeOrbitCam == null) traineeOrbitCam = traineeCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
            }
            if (coachOrbitCam == null && coachCamera != null)
            {
                coachOrbitCam = coachCamera.GetComponent<SplitScreenOrbitCamera>();
                if (coachOrbitCam == null) coachOrbitCam = coachCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
            }

            if (traineeOrbitCam != null && coachOrbitCam != null)
            {
                if (traineeOrbitCam.linkedCamera == null) traineeOrbitCam.linkedCamera = coachOrbitCam;
                if (coachOrbitCam.linkedCamera == null) coachOrbitCam.linkedCamera = traineeOrbitCam;
            }

            // Avatars
            if (traineeAvatarRoot == null)
            {
                traineeAvatarRoot = FindAvatarRoot(ref traineeAvatarRoot, traineeAnimator, "Trainee_Studio", "Trainee_Avatar");
            }
            if (traineeAnimator == null)
            {
                if (traineeAvatarRoot != null) traineeAnimator = traineeAvatarRoot.GetComponentInChildren<Animator>();
                else
                {
                    var anims = Resources.FindObjectsOfTypeAll<Animator>();
                    for (int i = 0; i < anims.Length; i++)
                    {
                        if (anims[i] != null && anims[i].name.Contains("Trainee"))
                        {
                            traineeAnimator = anims[i];
                            break;
                        }
                    }
                }
            }

            if (coachAvatarRoot == null)
            {
                coachAvatarRoot = FindAvatarRoot(ref coachAvatarRoot, coachAnimator, "Coach_Studio", "Coach_Avatar");
            }
            if (coachAnimator == null)
            {
                if (coachAvatarRoot != null) coachAnimator = coachAvatarRoot.GetComponentInChildren<Animator>();
                else
                {
                    var anims = Resources.FindObjectsOfTypeAll<Animator>();
                    for (int i = 0; i < anims.Length; i++)
                    {
                        if (anims[i] != null && anims[i].name.Contains("Coach"))
                        {
                            coachAnimator = anims[i];
                            break;
                        }
                    }
                }
            }

            EnsureValidAvatarInstance(true);
            EnsureValidAvatarInstance(false);

            EnsureHumanoidAvatar(coachAnimator);
            EnsureHumanoidAvatar(traineeAnimator);

            if (coachAnimator != null) coachAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (traineeAnimator != null) traineeAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (traineeCamera != null)
            {
                traineeCamera.cullingMask = GetCameraCullingMask(isCoach: false);
                traineeCamera.nearClipPlane = 0.1f;
                traineeCamera.farClipPlane = 500f;
                traineeCamera.rect = new Rect(0f, 0f, 0.5f, 1f);
                if (traineeOrbitCam != null) traineeOrbitCam.viewportRect = new Rect(0f, 0f, 0.5f, 1f);
            }
            if (coachCamera != null)
            {
                coachCamera.cullingMask = GetCameraCullingMask(isCoach: true);
                coachCamera.nearClipPlane = 0.1f;
                coachCamera.farClipPlane = 500f;
                coachCamera.rect = new Rect(0.5f, 0f, 0.5f, 1f);
                if (coachOrbitCam != null) coachOrbitCam.viewportRect = new Rect(0.5f, 0f, 0.5f, 1f);
            }

            EnsureStudioIsolation();

            if (coachAvatarRoot != null)
            {
                var smrs = coachAvatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++) smrs[i].updateWhenOffscreen = true;
            }
            if (traineeAvatarRoot != null)
            {
                var smrs = traineeAvatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++) smrs[i].updateWhenOffscreen = true;
            }

            if (traineeOrbitCam != null && traineeOrbitCam.target == null && traineeAvatarRoot != null)
            {
                traineeOrbitCam.target = traineeAvatarRoot.transform;
            }
            if (coachOrbitCam != null && coachOrbitCam.target == null && coachAvatarRoot != null)
            {
                coachOrbitCam.target = coachAvatarRoot.transform;
            }

            // Coach Screen UI
            if (loadCoachButton == null)
            {
                var btn = GameObject.Find("Btn_LoadCoachMotion");
                if (btn != null) loadCoachButton = btn.GetComponent<Button>();
            }
            if (coachTitleText == null)
            {
                var go = GameObject.Find("Text_CoachClipTitle");
                if (go != null) coachTitleText = go.GetComponent<TextMeshProUGUI>();
            }
            if (coachTitleText != null)
            {
                var crt = coachTitleText.GetComponent<RectTransform>();
                if (crt != null) crt.anchoredPosition = new Vector2(12f, -35f);
            }
            if (coachAthleteText == null)
            {
                var go = GameObject.Find("Text_CoachAthlete");
                if (go != null) coachAthleteText = go.GetComponent<TextMeshProUGUI>();
            }
            if (coachFramesText == null)
            {
                var go = GameObject.Find("Text_CoachFrames");
                if (go != null) coachFramesText = go.GetComponent<TextMeshProUGUI>();
            }

            // Trainee Screen UI
            if (loadTraineeButton == null)
            {
                var btn = GameObject.Find("Btn_LoadTraineeMotion");
                if (btn != null) loadTraineeButton = btn.GetComponent<Button>();
            }
            if (traineeTitleText == null)
            {
                var go = GameObject.Find("Text_TraineeClipTitle");
                if (go != null) traineeTitleText = go.GetComponent<TextMeshProUGUI>();
            }
            if (traineeTitleText != null)
            {
                var trt = traineeTitleText.GetComponent<RectTransform>();
                if (trt != null) trt.anchoredPosition = new Vector2(12f, -35f);
            }
            if (traineeAthleteText == null)
            {
                var go = GameObject.Find("Text_TraineeAthlete");
                if (go != null) traineeAthleteText = go.GetComponent<TextMeshProUGUI>();
            }
            if (traineeFramesText == null)
            {
                var go = GameObject.Find("Text_TraineeFrames");
                if (go != null) traineeFramesText = go.GetComponent<TextMeshProUGUI>();
            }

            // Empty State Prompts
            if (coachPrompt == null)
            {
                var go = GameObject.Find("Placeholder_Prompt_Coach");
                if (go != null) coachPrompt = go;
            }
            if (traineePrompt == null)
            {
                var go = GameObject.Find("Placeholder_Prompt_Trainee");
                if (go != null) traineePrompt = go;
            }

            // Timeline & Transport
            if (traineeTimelineBar == null)
            {
                var tBarGO = GameObject.Find("Trainee_TimelineBar");
                if (tBarGO != null) traineeTimelineBar = tBarGO.GetComponent<SplitScreenTimelineBar>();
            }
            if (coachTimelineBar == null)
            {
                var cBarGO = GameObject.Find("Coach_TimelineBar");
                if (cBarGO != null) coachTimelineBar = cBarGO.GetComponent<SplitScreenTimelineBar>();
            }
            if (timelineSlider == null)
            {
                if (traineeTimelineBar != null && traineeTimelineBar.SliderComponent != null)
                {
                    timelineSlider = traineeTimelineBar.SliderComponent;
                }
                else
                {
                    var sld = GameObject.Find("Timeline_Scrubber");
                    if (sld != null) timelineSlider = sld.GetComponent<Slider>();
                }
            }
            if (playPauseButton == null)
            {
                var btn = GameObject.Find("Btn_PlayPause");
                if (btn != null)
                {
                    playPauseButton = btn.GetComponent<Button>();
                    playPauseButtonText = btn.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (stepBackButton == null)
            {
                var btn = GameObject.Find("Btn_StepBack");
                if (btn != null) stepBackButton = btn.GetComponent<Button>();
            }
            if (stepForwardButton == null)
            {
                var btn = GameObject.Find("Btn_StepForward");
                if (btn != null) stepForwardButton = btn.GetComponent<Button>();
            }
            if (loopToggle == null)
            {
                var tgl = GameObject.Find("Toggle_Loop");
                if (tgl != null) loopToggle = tgl.GetComponent<Toggle>();
            }

            // Speeds
            if (speedQuarterBtn == null)
            {
                var btn = GameObject.Find("Btn_SpeedQuarter");
                if (btn != null) speedQuarterBtn = btn.GetComponent<Button>();
            }
            if (speedHalfBtn == null)
            {
                var btn = GameObject.Find("Btn_SpeedHalf");
                if (btn != null) speedHalfBtn = btn.GetComponent<Button>();
            }
            if (speedNormalBtn == null)
            {
                var btn = GameObject.Find("Btn_SpeedNormal");
                if (btn != null) speedNormalBtn = btn.GetComponent<Button>();
            }
            if (speedDoubleBtn == null)
            {
                var btn = GameObject.Find("Btn_SpeedDouble");
                if (btn != null) speedDoubleBtn = btn.GetComponent<Button>();
            }

            // Readouts & Offsets
            if (timecodeText == null)
            {
                var go = GameObject.Find("Text_Timecode");
                if (go != null) timecodeText = go.GetComponent<TextMeshProUGUI>();
            }
            if (frameCounterText == null)
            {
                var go = GameObject.Find("Text_FrameCounter");
                if (go != null) frameCounterText = go.GetComponent<TextMeshProUGUI>();
            }
            if (statusBannerText == null)
            {
                var go = GameObject.Find("Text_StatusBanner");
                if (go != null) statusBannerText = go.GetComponent<TextMeshProUGUI>();
            }
            if (offsetMinusBtn == null)
            {
                var btn = GameObject.Find("Btn_OffsetMinus");
                if (btn != null) offsetMinusBtn = btn.GetComponent<Button>();
            }
            if (offsetPlusBtn == null)
            {
                var btn = GameObject.Find("Btn_OffsetPlus");
                if (btn != null) offsetPlusBtn = btn.GetComponent<Button>();
            }
            if (offsetResetBtn == null)
            {
                var btn = GameObject.Find("Btn_OffsetReset");
                if (btn != null) offsetResetBtn = btn.GetComponent<Button>();
            }
            if (offsetText == null)
            {
                var go = GameObject.Find("Text_OffsetValue");
                if (go != null) offsetText = go.GetComponent<TextMeshProUGUI>();
            }

            // Top Nav
            if (backToMainButton == null)
            {
                var btn = GameObject.Find("Btn_BackToMain");
                if (btn != null) backToMainButton = btn.GetComponent<Button>();
            }
            if (syncCamerasButton == null)
            {
                var btn = GameObject.Find("Btn_SyncCameras");
                if (btn != null)
                {
                    syncCamerasButton = btn.GetComponent<Button>();
                    syncCamerasButtonText = btn.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (resetCamerasButton == null)
            {
                var btn = GameObject.Find("Btn_ResetCameras");
                if (btn != null) resetCamerasButton = btn.GetComponent<Button>();
            }
            if (resetSessionButton == null)
            {
                var btn = GameObject.Find("Btn_ResetSession");
                if (btn != null) resetSessionButton = btn.GetComponent<Button>();
            }
            if (resetButton == null)
            {
                var btn = GameObject.Find("Btn_ResetSession") ?? GameObject.Find("Btn_Reset") ?? GameObject.Find("Btn_OffsetReset");
                if (btn != null) resetButton = btn.GetComponent<Button>();
                else if (offsetResetBtn != null) resetButton = offsetResetBtn;
            }

            // Loading Screen Transition
            if (loadingScreenOverlay == null)
            {
                var go = GameObject.Find("Loading_Screen_Overlay");
                if (go != null)
                {
                    loadingScreenOverlay = go;
                    BindLoadingScreenReferences(go.transform);
                }
            }

            // UI Overlays & Immersive Mode Controls
            if (topNavbar == null)
            {
                var go = GameObject.Find("Top_Navbar");
                if (go != null) topNavbar = go;
            }
            if (traineeHUD == null)
            {
                var go = GameObject.Find("Trainee_Screen_HUD");
                if (go != null) traineeHUD = go;
            }
            if (coachHUD == null)
            {
                var go = GameObject.Find("Coach_Screen_HUD");
                if (go != null) coachHUD = go;
            }
            if (bottomTimelineDeck == null)
            {
                var go = GameObject.Find("Bottom_TimelineDeck");
                if (go != null) bottomTimelineDeck = go;
            }
            if (centerDivider == null)
            {
                var go = GameObject.Find("Center_Split_Divider");
                if (go != null) centerDivider = go;
            }
            if (toggleUIButton == null)
            {
                var btn = GameObject.Find("Btn_ToggleUI");
                if (btn != null)
                {
                    toggleUIButton = btn.GetComponent<Button>();
                    toggleUIButtonText = btn.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (hideUIOnPlayToggle == null)
            {
                var tgl = GameObject.Find("Toggle_HideUIOnPlay");
                if (tgl != null) hideUIOnPlayToggle = tgl.GetComponent<Toggle>();
            }
            if (floatingShowUIButton == null)
            {
                var btn = GameObject.Find("Btn_FloatingShowUI");
                if (btn != null) floatingShowUIButton = btn.GetComponent<Button>();
            }
            // Remove legacy secondary unhide button if lingering in hierarchy
            var legacyBottomBtn = GameObject.Find("Btn_UnhideUI_Bottom");
            if (legacyBottomBtn != null)
            {
                if (Application.isPlaying) Destroy(legacyBottomBtn);
                else DestroyImmediate(legacyBottomBtn);
            }
            unhideUIButton = null;
            if (tutorialButton == null)
            {
                var btn = GameObject.Find("Btn_HelpTutorial");
                if (btn != null) tutorialButton = btn.GetComponent<Button>();
            }
            if (tutorialController == null)
            {
                tutorialController = GetComponent<CoachTraineeSplitScreenTutorialController>();
                if (tutorialController == null) tutorialController = UnityEngine.Object.FindFirstObjectByType<CoachTraineeSplitScreenTutorialController>();
            }

            // Selection Highlight Frames & 3D Avatar Highlights
            if (traineeSelectionFrame == null)
            {
                var go = GameObject.Find("Trainee_Selection_Frame");
                if (go != null) traineeSelectionFrame = go;
            }
            if (coachSelectionFrame == null)
            {
                var go = GameObject.Find("Coach_Selection_Frame");
                if (go != null) coachSelectionFrame = go;
            }

            // InfoCard Indicator Badges
            if (traineeIndicatorBadge == null)
            {
                var go = GameObject.Find("Badge_Trainee");
                if (go != null) traineeIndicatorBadge = go.GetComponent<Image>();
            }
            if (coachIndicatorBadge == null)
            {
                var go = GameObject.Find("Badge_Coach");
                if (go != null) coachIndicatorBadge = go.GetComponent<Image>();
            }

            // Athlete Height & Head Reference Controls
            if (traineeHeightButton == null)
            {
                var btn = GameObject.Find("Btn_TraineeHeight");
                if (btn != null)
                {
                    traineeHeightButton = btn.GetComponent<Button>();
                    traineeHeightButtonText = btn.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (coachHeightButton == null)
            {
                var btn = GameObject.Find("Btn_CoachHeight");
                if (btn != null)
                {
                    coachHeightButton = btn.GetComponent<Button>();
                    coachHeightButtonText = btn.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (biometricsButton == null)
            {
                var btn = GameObject.Find("Btn_AthleteBiometrics");
                if (btn != null)
                {
                    biometricsButton = btn.GetComponent<Button>();
                    biometricsButtonText = btn.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (toggleHeadLineButton == null)
            {
                var btn = GameObject.Find("Btn_ToggleHeadLine");
                if (btn != null)
                {
                    toggleHeadLineButton = btn.GetComponent<Button>();
                    toggleHeadLineButtonText = btn.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (coachHeadReferenceLine == null)
            {
                var go = GameObject.Find("SplitScreen_CoachHeadReferenceLine");
                if (go != null)
                {
                    coachHeadReferenceLine = go.GetComponent<RectTransform>();
                    coachHeadReferenceLineText = go.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (traineeHeadReferenceLine == null)
            {
                var go = GameObject.Find("SplitScreen_TraineeHeadReferenceLine");
                if (go != null)
                {
                    traineeHeadReferenceLine = go.GetComponent<RectTransform>();
                    traineeHeadReferenceLineText = go.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
            if (headReferenceLine == null)
            {
                var go = GameObject.Find("SplitScreen_HeadReferenceLine");
                if (go != null)
                {
                    headReferenceLine = go.GetComponent<RectTransform>();
                    headReferenceLineText = go.GetComponentInChildren<TextMeshProUGUI>();
                }
                else
                {
                    headReferenceLine = coachHeadReferenceLine;
                    headReferenceLineText = coachHeadReferenceLineText;
                }
            }
            if (heightInputPopup == null)
            {
                var go = GameObject.Find("Height_Input_Popup");
                if (go != null)
                {
                    heightInputPopup = go;
                    BindHeightPopupReferences(go.transform);
                }
            }
            if (floatingErrorBanner == null)
            {
                var go = GameObject.Find("SplitScreen_FloatingErrorBanner");
                if (go != null)
                {
                    floatingErrorBanner = go.GetComponent<RectTransform>();
                    floatingErrorText = go.GetComponentInChildren<TextMeshProUGUI>();
                }
            }

            EnsureDualTimelineBars();
            EnsureStageControls();
            EnsurePlayheadStyling();
            DisableKeyboardNavigationOnUI();
        }

        /// <summary>
        /// Ensures both Trainee (left) and Coach (right) have dedicated DaVinci-style timeline bars
        /// inside Bottom_TimelineDeck (upgrading any legacy single-slider baked scene at runtime).
        /// </summary>
        public void EnsureDualTimelineBars()
        {
            if (bottomTimelineDeck == null)
            {
                var deckGO = GameObject.Find("Bottom_TimelineDeck");
                if (deckGO != null) bottomTimelineDeck = deckGO;
            }
            if (bottomTimelineDeck == null) return;

            RectTransform deckRect = bottomTimelineDeck.GetComponent<RectTransform>();
            if (deckRect != null && deckRect.sizeDelta.y < BottomTimelineDeckHeight)
            {
                deckRect.sizeDelta = new Vector2(deckRect.sizeDelta.x, BottomTimelineDeckHeight);
            }

            Transform statusT = bottomTimelineDeck.transform.Find("Text_StatusBanner");
            if (statusT is RectTransform statusRect)
            {
                statusRect.anchoredPosition = new Vector2(0f, -6f);
                statusRect.sizeDelta = new Vector2(statusRect.sizeDelta.x, 16f);
            }

            // Hide/remove legacy single Timeline_Scrubber if migrating from an older baked scene
            Transform legacyScrubber = bottomTimelineDeck.transform.Find("Timeline_Scrubber");
            if (legacyScrubber != null)
            {
                if (timelineSlider != null && timelineSlider.transform == legacyScrubber)
                {
                    timelineSlider = null;
                }
                legacyScrubber.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(legacyScrubber.gameObject);
                else DestroyImmediate(legacyScrubber.gameObject);
            }

            Transform dualRowT = bottomTimelineDeck.transform.Find("Dual_TimelineRow");
            if (dualRowT == null)
            {
                GameObject dualRowGO = new GameObject("Dual_TimelineRow", typeof(RectTransform));
                dualRowGO.transform.SetParent(bottomTimelineDeck.transform, false);
                RectTransform dualRect = dualRowGO.GetComponent<RectTransform>();
                dualRect.anchorMin = new Vector2(0f, 1f);
                dualRect.anchorMax = new Vector2(1f, 1f);
                dualRect.pivot = new Vector2(0.5f, 1f);
                dualRect.anchoredPosition = new Vector2(0f, -24f);
                dualRect.sizeDelta = new Vector2(0f, 62f);
                dualRowT = dualRowGO.transform;

                Transform transportT = bottomTimelineDeck.transform.Find("Transport_Row");
                if (transportT != null)
                {
                    dualRowT.SetSiblingIndex(transportT.GetSiblingIndex());
                }
            }

            Transform traineeSlotT = dualRowT.Find("Trainee_TimelineSlot");
            if (traineeSlotT == null)
            {
                GameObject traineeSlotGO = new GameObject("Trainee_TimelineSlot", typeof(RectTransform));
                traineeSlotGO.transform.SetParent(dualRowT, false);
                traineeSlotT = traineeSlotGO.transform;
            }
            ConfigureTimelineSlotRect(traineeSlotT.GetComponent<RectTransform>(), isCoachSide: false);

            if (traineeTimelineBar == null)
            {
                Transform existingTrainee = traineeSlotT.Find("Trainee_TimelineBar");
                if (existingTrainee != null)
                {
                    traineeTimelineBar = existingTrainee.GetComponent<SplitScreenTimelineBar>();
                }
                else
                {
                    traineeTimelineBar = SplitScreenTimelineBar.Create("Trainee_TimelineBar", traineeSlotT, isCoachSide: false, OnTraineeTimelineScrubbed);
                }
            }

            Transform coachSlotT = dualRowT.Find("Coach_TimelineSlot");
            if (coachSlotT == null)
            {
                GameObject coachSlotGO = new GameObject("Coach_TimelineSlot", typeof(RectTransform));
                coachSlotGO.transform.SetParent(dualRowT, false);
                coachSlotT = coachSlotGO.transform;
            }
            ConfigureTimelineSlotRect(coachSlotT.GetComponent<RectTransform>(), isCoachSide: true);

            if (coachTimelineBar == null)
            {
                Transform existingCoach = coachSlotT.Find("Coach_TimelineBar");
                if (existingCoach != null)
                {
                    coachTimelineBar = existingCoach.GetComponent<SplitScreenTimelineBar>();
                }
                else
                {
                    coachTimelineBar = SplitScreenTimelineBar.Create("Coach_TimelineBar", coachSlotT, isCoachSide: true, OnCoachTimelineScrubbed);
                }
            }

            if (traineeTimelineBar != null)
            {
                traineeTimelineBar.BindScrubCallback(OnTraineeTimelineScrubbed);
                if (timelineSlider == null) timelineSlider = traineeTimelineBar.SliderComponent;
            }
            if (coachTimelineBar != null)
            {
                coachTimelineBar.BindScrubCallback(OnCoachTimelineScrubbed);
            }

            RepositionBottomOverlaysAboveDeck();
        }

        /// <summary>
        /// Positions a dedicated timeline slot inside Dual_TimelineRow with outer padding and a clear center gap.
        /// </summary>
        public static void ConfigureTimelineSlotRect(RectTransform slotRect, bool isCoachSide)
        {
            if (slotRect == null) return;
            slotRect.anchorMin = new Vector2(isCoachSide ? 0.5f : 0f, 0f);
            slotRect.anchorMax = new Vector2(isCoachSide ? 1f : 0.5f, 1f);
            slotRect.offsetMin = new Vector2(isCoachSide ? TimelineCenterHalfGap : TimelineOuterMargin, 0f);
            slotRect.offsetMax = new Vector2(isCoachSide ? -TimelineOuterMargin : -TimelineCenterHalfGap, 0f);
        }

        private void RepositionBottomOverlaysAboveDeck()
        {
            float toolbarY = BottomTimelineDeckHeight + 10f;
            float hintY = BottomTimelineDeckHeight + 45f;
            float frameMinY = BottomTimelineDeckHeight + 1f;

            if (traineeSelectionFrame != null)
            {
                var rt = traineeSelectionFrame.GetComponent<RectTransform>();
                if (rt != null && rt.offsetMin.y < frameMinY) rt.offsetMin = new Vector2(rt.offsetMin.x, frameMinY);
            }
            if (coachSelectionFrame != null)
            {
                var rt = coachSelectionFrame.GetComponent<RectTransform>();
                if (rt != null && rt.offsetMin.y < frameMinY) rt.offsetMin = new Vector2(rt.offsetMin.x, frameMinY);
            }
            if (floatingErrorBanner != null && floatingErrorBanner.anchoredPosition.y < toolbarY)
            {
                floatingErrorBanner.anchoredPosition = new Vector2(floatingErrorBanner.anchoredPosition.x, toolbarY);
            }

            RepositionOverlayPair(traineeHUD, "Trainee_Camera_Bar", "Text_TraineeCamHint", toolbarY, hintY);
            RepositionOverlayPair(coachHUD, "Coach_Camera_Bar", "Text_CoachCamHint", toolbarY, hintY);
        }

        private static void RepositionOverlayPair(GameObject hudGO, string barName, string hintName, float toolbarY, float hintY)
        {
            if (hudGO == null) return;
            Transform barT = hudGO.transform.Find(barName);
            if (barT is RectTransform barRT && barRT.anchoredPosition.y < toolbarY)
            {
                barRT.anchoredPosition = new Vector2(barRT.anchoredPosition.x, toolbarY);
            }
            Transform hintT = hudGO.transform.Find(hintName);
            if (hintT is RectTransform hintRT && hintRT.anchoredPosition.y < hintY)
            {
                hintRT.anchoredPosition = new Vector2(hintRT.anchoredPosition.x, hintY);
            }
        }

        private void StartSideThumbnailGeneration(bool isCoach)
        {
            if (!Application.isPlaying || !gameObject.activeInHierarchy) return;

            if (isCoach)
            {
                if (coachThumbCoroutine != null) StopCoroutine(coachThumbCoroutine);
                if (coachTimelineBar != null) coachTimelineBar.ClearThumbnails();
                if (coachFrames != null && coachFrames.Count > 0)
                {
                    coachThumbCoroutine = StartCoroutine(GenerateSideThumbnailsRoutine(isCoach: true));
                }
            }
            else
            {
                if (traineeThumbCoroutine != null) StopCoroutine(traineeThumbCoroutine);
                if (traineeTimelineBar != null) traineeTimelineBar.ClearThumbnails();
                if (traineeFrames != null && traineeFrames.Count > 0)
                {
                    traineeThumbCoroutine = StartCoroutine(GenerateSideThumbnailsRoutine(isCoach: false));
                }
            }
        }

        private IEnumerator GenerateSideThumbnailsRoutine(bool isCoach)
        {
            SplitScreenTimelineBar bar = isCoach ? coachTimelineBar : traineeTimelineBar;
            List<KinematicRingBuffer.FrameData> frames = isCoach ? coachFrames : traineeFrames;
            Animator anim = isCoach ? coachAnimator : traineeAnimator;
            Camera cam = isCoach ? coachCamera : traineeCamera;

            if (bar == null || frames == null || frames.Count == 0 || anim == null || cam == null)
            {
                yield break;
            }

            int slotCount = bar.FilmstripSlots.Count;
            if (slotCount <= 0) yield break;

            const int thumbW = 192;
            const int thumbH = 108;
            RenderTexture thumbRT = RenderTexture.GetTemporary(thumbW, thumbH, 16, RenderTextureFormat.ARGB32);

            for (int i = 0; i < slotCount; i++)
            {
                frames = isCoach ? coachFrames : traineeFrames;
                if (frames == null || frames.Count == 0) break;

                while (isPlaying || isUserScrubbing)
                {
                    yield return null;
                }

                float t = slotCount > 1 ? (float)i / (slotCount - 1) : 0f;
                int sampleFrame = Mathf.Clamp(Mathf.RoundToInt(t * (frames.Count - 1)), 0, frames.Count - 1);

                SetAvatarVisibility(isCoach, true);
                ApplyFrameToAvatar(frames[sampleFrame], anim);

                RenderTexture prevTarget = cam.targetTexture;
                Rect prevRect = cam.rect;
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                cam.targetTexture = thumbRT;
                cam.Render();
                cam.targetTexture = prevTarget;
                cam.rect = prevRect;

                RenderTexture prevActive = RenderTexture.active;
                RenderTexture.active = thumbRT;
                Texture2D tex = new Texture2D(thumbW, thumbH, TextureFormat.RGB24, false);
                tex.name = isCoach ? $"Coach_Thumb_{i}" : $"Trainee_Thumb_{i}";
                tex.ReadPixels(new Rect(0, 0, thumbW, thumbH), 0, 0);
                tex.Apply();
                RenderTexture.active = prevActive;

                bar.RegisterOwnedThumbnail(i, tex);
                yield return null;
            }

            RenderTexture.ReleaseTemporary(thumbRT);
            ApplyCurrentPoses();

            if (isCoach) coachThumbCoroutine = null;
            else traineeThumbCoroutine = null;
        }

        /// <summary>
        /// Applies sleek, modern sizing to the timeline scrubber playhead handle,
        /// ensuring it remains refined and compact across both runtime and baked scenes.
        /// </summary>
        public void EnsurePlayheadStyling(float targetWidth = 6f, float targetHeight = 14f)
        {
            if (timelineSlider == null)
            {
                var sld = GameObject.Find("Timeline_Scrubber");
                if (sld != null) timelineSlider = sld.GetComponent<Slider>();
            }

            if (timelineSlider == null) return;
            if ((traineeTimelineBar != null && timelineSlider == traineeTimelineBar.SliderComponent) ||
                (coachTimelineBar != null && timelineSlider == coachTimelineBar.SliderComponent))
            {
                return;
            }

            // Handle Slide Area adjustment
            Transform handleArea = timelineSlider.transform.Find("Handle Slide Area");
            if (handleArea != null && handleArea is RectTransform haRect)
            {
                haRect.offsetMin = new Vector2(5f, 0f);
                haRect.offsetMax = new Vector2(-5f, 0f);
            }

            RectTransform hRect = timelineSlider.handleRect;
            if (hRect == null && handleArea != null)
            {
                Transform handleTr = handleArea.Find("Handle");
                if (handleTr != null)
                {
                    hRect = handleTr.GetComponent<RectTransform>();
                    timelineSlider.handleRect = hRect;
                }
            }

            if (hRect != null)
            {
                float parentHeight = 20f;
                if (hRect.parent is RectTransform parentRT)
                {
                    if (parentRT.rect.height > 0f) parentHeight = parentRT.rect.height;
                    else if (parentRT.sizeDelta.y > 0f) parentHeight = parentRT.sizeDelta.y;
                }

                // Unity's Slider stretches handle vertically (anchorMin.y=0, anchorMax.y=1).
                // sizeDelta.y = targetHeight - parentHeight produces the exact desired pixel height.
                hRect.sizeDelta = new Vector2(targetWidth, targetHeight - parentHeight);

                var img = hRect.GetComponent<Image>();
                if (img != null)
                {
                    img.color = ModernUITheme.TimelineHandle;
                    img.raycastTarget = true;
                }

                ModernUITheme.ApplyButtonOutline(hRect.gameObject, ModernUITheme.ResolveRedPlayhead);
            }
        }

        /// <summary>
        /// Disables uGUI keyboard navigation (arrow keys/space/enter submit) on all buttons, toggles,
        /// and sliders across the split screen canvas so Spacebar is 100% dedicated to motion playback transport.
        /// </summary>
        public void DisableKeyboardNavigationOnUI()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Selectable[] selectables = canvas.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                var s = selectables[i];
                if (s == null) continue;
                if (s is TMP_InputField || s is UnityEngine.UI.InputField) continue;
                var nav = s.navigation;
                nav.mode = Navigation.Mode.None;
                s.navigation = nav;
            }
        }

        /// <summary>
        /// Guarantees that the Top Navbar toggle button, Timeline Deck auto-hide toggle,
        /// and Canvas floating un-hide pill are present and wired in both baked and runtime scenes.
        /// </summary>
        public void EnsureUIHidingControls()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                var cGO = GameObject.Find("Canvas");
                if (cGO != null) canvas = cGO.GetComponent<Canvas>();
            }
            if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            // 1. Top Navbar toggle button
            if (toggleUIButton == null && topNavbar != null)
            {
                Transform rightControls = topNavbar.transform.Find("Right_Controls");
                if (rightControls != null)
                {
                    Transform existing = rightControls.Find("Btn_ToggleUI");
                    if (existing != null)
                    {
                        toggleUIButton = existing.GetComponent<Button>();
                        toggleUIButtonText = existing.GetComponentInChildren<TextMeshProUGUI>();
                        string icon = isUIHidden ? "icon_eye_closed" : "icon_eye";
                        string label = isUIHidden ? "SHOW UI  [H]" : "HIDE UI  [H]";
                        AttachOrUpdateButtonIcon(existing.gameObject, icon, ModernUITheme.TextPrimary, label, ModernUITheme.TextPrimary, 14f, 6f);
                    }
                    else
                    {
                        GameObject btnGO = new GameObject("Btn_ToggleUI", typeof(RectTransform), typeof(Image), typeof(Button));
                        btnGO.transform.SetParent(rightControls, false);
                        btnGO.transform.SetSiblingIndex(0);
                        RectTransform rt = btnGO.GetComponent<RectTransform>();
                        rt.sizeDelta = new Vector2(130, 30);
                        Image img = btnGO.GetComponent<Image>();
                        img.color = ModernUITheme.ResolveCardBg;
                        ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.ResolveBorder);

                        AttachOrUpdateButtonIcon(btnGO, "icon_eye", ModernUITheme.TextPrimary, "HIDE UI  [H]", ModernUITheme.TextPrimary, 14f, 6f);

                        toggleUIButton = btnGO.GetComponent<Button>();
                        toggleUIButtonText = btnGO.GetComponentInChildren<TextMeshProUGUI>();

                        RectTransform rcRT = rightControls.GetComponent<RectTransform>();
                        if (rcRT != null && rcRT.sizeDelta.x < 445)
                        {
                            rcRT.sizeDelta = new Vector2(445, 36);
                        }
                    }
                }
            }

            // 2. Hide UI on Play Toggle in Bottom Timeline Deck
            if (hideUIOnPlayToggle == null && bottomTimelineDeck != null)
            {
                Transform centerCluster = bottomTimelineDeck.transform.Find("Transport_Row/Center_TransportCluster");
                if (centerCluster != null)
                {
                    Transform existing = centerCluster.Find("Toggle_HideUIOnPlay");
                    if (existing != null)
                    {
                        hideUIOnPlayToggle = existing.GetComponent<Toggle>();
                    }
                    else
                    {
                        Transform loopT = centerCluster.Find("Toggle_Loop");
                        int sibIdx = loopT != null ? loopT.GetSiblingIndex() + 1 : centerCluster.childCount;

                        GameObject tglGO = new GameObject("Toggle_HideUIOnPlay", typeof(RectTransform), typeof(Toggle));
                        tglGO.transform.SetParent(centerCluster, false);
                        tglGO.transform.SetSiblingIndex(sibIdx);
                        RectTransform tRect = tglGO.GetComponent<RectTransform>();
                        tRect.sizeDelta = new Vector2(115f, 26f);

                        Toggle tgl = tglGO.GetComponent<Toggle>();

                        GameObject bgGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
                        bgGO.transform.SetParent(tglGO.transform, false);
                        RectTransform bgRect = bgGO.GetComponent<RectTransform>();
                        bgRect.anchorMin = new Vector2(0f, 0.5f); bgRect.anchorMax = new Vector2(0f, 0.5f);
                        bgRect.pivot = new Vector2(0f, 0.5f);
                        bgRect.sizeDelta = new Vector2(16f, 16f);
                        bgRect.anchoredPosition = new Vector2(2f, 0f);
                        Image bgImg = bgGO.GetComponent<Image>();
                        bgImg.color = ModernUITheme.ResolveCardBg;
                        ModernUITheme.ApplyButtonOutline(bgGO, ModernUITheme.ResolveBorder);

                        GameObject checkGO = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
                        checkGO.transform.SetParent(bgGO.transform, false);
                        RectTransform cRect = checkGO.GetComponent<RectTransform>();
                        cRect.anchorMin = new Vector2(0.2f, 0.2f); cRect.anchorMax = new Vector2(0.8f, 0.8f);
                        cRect.offsetMin = cRect.offsetMax = Vector2.zero;
                        Image checkImg = checkGO.GetComponent<Image>();
                        checkImg.color = ModernUITheme.TextAccentCyan;

                        GameObject labelGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                        labelGO.transform.SetParent(tglGO.transform, false);
                        RectTransform lRect = labelGO.GetComponent<RectTransform>();
                        lRect.anchorMin = new Vector2(0f, 0f); lRect.anchorMax = new Vector2(1f, 1f);
                        lRect.offsetMin = new Vector2(24f, 0f); lRect.offsetMax = Vector2.zero;
                        TextMeshProUGUI lTmp = labelGO.GetComponent<TextMeshProUGUI>();
                        lTmp.text = "Hide on Play";
                        lTmp.fontSize = 11;
                        lTmp.color = ModernUITheme.TextPrimary;
                        lTmp.alignment = TextAlignmentOptions.MidlineLeft;

                        tgl.targetGraphic = bgImg;
                        tgl.graphic = checkImg;
                        tgl.isOn = autoHideUIOnPlay;

                        hideUIOnPlayToggle = tgl;

                        RectTransform ccRT = centerCluster.GetComponent<RectTransform>();
                        if (ccRT != null && ccRT.sizeDelta.x < 685)
                        {
                            ccRT.sizeDelta = new Vector2(685, 32);
                        }
                    }
                }
            }

            // 3. Floating Show UI Pill (on Canvas)
            if (floatingShowUIButton == null && canvas != null)
            {
                Transform existing = canvas.transform.Find("Btn_FloatingShowUI");
                if (existing != null)
                {
                    floatingShowUIButton = existing.GetComponent<Button>();
                }
                else
                {
                    GameObject floatBtnGO = new GameObject("Btn_FloatingShowUI", typeof(RectTransform), typeof(Image), typeof(Button));
                    floatBtnGO.transform.SetParent(canvas.transform, false);
                    RectTransform fsRect = floatBtnGO.GetComponent<RectTransform>();
                    fsRect.anchorMin = fsRect.anchorMax = fsRect.pivot = new Vector2(1f, 1f);
                    fsRect.anchoredPosition = new Vector2(-16f, -16f);
                    fsRect.sizeDelta = new Vector2(145f, 32f);

                    Image img = floatBtnGO.GetComponent<Image>();
                    img.color = ModernUITheme.ResolvePanelBg;
                    ModernUITheme.ApplyButtonOutline(floatBtnGO, ModernUITheme.TextAccentCyan);

                    AttachOrUpdateButtonIcon(floatBtnGO, "icon_eye", ModernUITheme.TextAccentCyan, "UNHIDE UI  [H]", ModernUITheme.TextAccentCyan, 14f, 6f);

                    floatingShowUIButton = floatBtnGO.GetComponent<Button>();
                    floatBtnGO.SetActive(isUIHidden);
                }
            }

            if (floatingShowUIButton != null)
            {
                floatingShowUIButton.onClick.RemoveAllListeners();
                floatingShowUIButton.onClick.AddListener(() =>
                {
                    wasHiddenByPlay = false;
                    SetUIVisibility(true, true);
                });
                floatingShowUIButton.gameObject.SetActive(isUIHidden);
                AttachOrUpdateButtonIcon(floatingShowUIButton.gameObject, "icon_eye", ModernUITheme.TextAccentCyan, "UNHIDE UI  [H]", ModernUITheme.TextAccentCyan, 14f, 6f);
                TooltipTrigger.SetTooltip(floatingShowUIButton.gameObject, "<b>Unhide UI Controls [H]</b>\nRestores full coach & trainee cards, navbar, timecodes, and toolbars.");
            }

            // 4. Remove any legacy second Unhide UI button next to Play button
            if (bottomTimelineDeck != null)
            {
                Transform centerCluster = bottomTimelineDeck.transform.Find("Transport_Row/Center_TransportCluster");
                if (centerCluster != null)
                {
                    Transform existing = centerCluster.Find("Btn_UnhideUI_Bottom");
                    if (existing != null)
                    {
                        if (Application.isPlaying) Destroy(existing.gameObject);
                        else DestroyImmediate(existing.gameObject);
                    }
                }
            }
            var strayUnhide = GameObject.Find("Btn_UnhideUI_Bottom");
            if (strayUnhide != null)
            {
                if (Application.isPlaying) Destroy(strayUnhide);
                else DestroyImmediate(strayUnhide);
            }
            unhideUIButton = null;
        }

        /// <summary>
        /// Guarantees that the Split Screen Onboarding Tutorial controller and '? TUTORIAL' button
        /// in the top navbar are present and wired in both baked and runtime scenes.
        /// </summary>
        public void EnsureTutorialControls()
        {
            if (tutorialController == null)
            {
                tutorialController = GetComponent<CoachTraineeSplitScreenTutorialController>();
                if (tutorialController == null) tutorialController = gameObject.AddComponent<CoachTraineeSplitScreenTutorialController>();
            }

            if (tutorialButton == null && topNavbar != null)
            {
                Transform rightControls = topNavbar.transform.Find("Right_Controls");
                if (rightControls != null)
                {
                    Transform existing = rightControls.Find("Btn_HelpTutorial");
                    if (existing != null)
                    {
                        tutorialButton = existing.GetComponent<Button>();
                    }
                    else
                    {
                        // Expand Right_Controls width if needed to prevent wrapping
                        RectTransform rcRect = rightControls.GetComponent<RectTransform>();
                        if (rcRect != null && rcRect.sizeDelta.x < 560f)
                        {
                            rcRect.sizeDelta = new Vector2(560f, rcRect.sizeDelta.y);
                        }

                        // Create Btn_HelpTutorial
                        GameObject btnGO = new GameObject("Btn_HelpTutorial", typeof(RectTransform), typeof(Image), typeof(Button));
                        btnGO.transform.SetParent(rightControls, false);
                        btnGO.transform.SetSiblingIndex(0); // Place at the start of right controls cluster

                        RectTransform rect = btnGO.GetComponent<RectTransform>();
                        rect.sizeDelta = new Vector2(95f, 30f);

                        Image img = btnGO.GetComponent<Image>();
                        img.color = ModernUITheme.ResolveCardBg;
                        ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.TextAccentCyan);

                        GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                        txtGO.transform.SetParent(btnGO.transform, false);
                        RectTransform txtRT = txtGO.GetComponent<RectTransform>();
                        txtRT.anchorMin = Vector2.zero; txtRT.anchorMax = Vector2.one;
                        txtRT.offsetMin = txtRT.offsetMax = Vector2.zero;
                        TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                        if (font != null) tmp.font = font;
                        tmp.text = "? TUTORIAL";
                        tmp.fontSize = 11;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.color = ModernUITheme.TextAccentCyan;
                        tmp.alignment = TextAlignmentOptions.Center;

                        tutorialButton = btnGO.GetComponent<Button>();
                    }
                }
            }

            if (tutorialButton != null)
            {
                tutorialButton.onClick.RemoveAllListeners();
                tutorialButton.onClick.AddListener(OnTutorialButtonClicked);
                TooltipTrigger.SetTooltip(tutorialButton.gameObject, "<b>Interactive Split Screen Tutorial [F1]</b>\nReplay the guided walkthrough to explore dual-angle comparison tools, minimalist scrubbing, and immersive view controls.");
            }
        }

        public void EnsureResetControls()
        {
            Transform rightControls = null;
            if (topNavbar != null)
            {
                rightControls = topNavbar.transform.Find("Right_Controls");
            }
            if (rightControls == null)
            {
                var rGO = GameObject.Find("Right_Controls");
                if (rGO != null) rightControls = rGO.transform;
            }

            if (rightControls != null)
            {
                // Ensure Right_Controls layout parameters are clean and avoid force-expanding widths
                RectTransform rcRect = rightControls.GetComponent<RectTransform>();
                if (rcRect != null && rcRect.sizeDelta.x < 690f)
                {
                    rcRect.sizeDelta = new Vector2(690f, 36f);
                }
                var rhlg = rightControls.GetComponent<HorizontalLayoutGroup>();
                if (rhlg != null)
                {
                    rhlg.childControlWidth = false;
                    rhlg.childForceExpandWidth = false;
                    rhlg.childControlHeight = true;
                    rhlg.spacing = 8;
                }

                if (resetSessionButton == null)
                {
                    Transform existing = rightControls.Find("Btn_ResetSession");
                    if (existing != null)
                    {
                        resetSessionButton = existing.GetComponent<Button>();
                        AttachOrUpdateButtonIcon(existing.gameObject, "icon_reset", ModernUITheme.TextPrimary, "RESET SESSION", ModernUITheme.TextPrimary, 14f, 6f);
                    }
                    else
                    {
                        var foundBtn = GameObject.Find("Btn_ResetSession");
                        if (foundBtn != null)
                        {
                            resetSessionButton = foundBtn.GetComponent<Button>();
                            AttachOrUpdateButtonIcon(foundBtn, "icon_reset", ModernUITheme.TextPrimary, "RESET SESSION", ModernUITheme.TextPrimary, 14f, 6f);
                        }
                    }
                }

                if (resetSessionButton == null)
                {
                    // Create Btn_ResetSession
                    GameObject btnGO = new GameObject("Btn_ResetSession", typeof(RectTransform), typeof(Image), typeof(Button));
                    btnGO.transform.SetParent(rightControls, false);
                    btnGO.transform.SetAsLastSibling();

                    RectTransform rect = btnGO.GetComponent<RectTransform>();
                    rect.sizeDelta = new Vector2(135f, 30f);

                    Image img = btnGO.GetComponent<Image>();
                    img.color = ModernUITheme.ResolveCardBg;
                    img.raycastTarget = true;
                    ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.ResolveBorder);

                    AttachOrUpdateButtonIcon(btnGO, "icon_reset", ModernUITheme.TextPrimary, "RESET SESSION", ModernUITheme.TextPrimary, 14f, 6f);

                    Button btn = btnGO.GetComponent<Button>();
                    btn.targetGraphic = img;
                    var bNav = btn.navigation;
                    bNav.mode = Navigation.Mode.None;
                    btn.navigation = bNav;

                    resetSessionButton = btn;
                }

                Transform rcT = rightControls.Find("Btn_ResetCameras");
                if (rcT != null)
                {
                    resetCamerasButton = rcT.GetComponent<Button>();
                    AttachOrUpdateButtonIcon(rcT.gameObject, "icon_reset", ModernUITheme.TextPrimary, "RESET VIEWS", ModernUITheme.TextPrimary, 14f, 6f);
                }
            }

            if (resetButton == null)
            {
                resetButton = resetSessionButton != null ? resetSessionButton : offsetResetBtn;
            }

            if (resetSessionButton != null)
            {
                resetSessionButton.onClick.RemoveAllListeners();
                resetSessionButton.onClick.AddListener(ResetSession);
                TooltipTrigger.SetTooltip(resetSessionButton.gameObject, "<b>Reset Session</b>\nUnloads coach and trainee motions, resets timecode, and clears handoff data.");
                var btnTxt = resetSessionButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
                var img = resetSessionButton.GetComponent<Image>();
                if (img != null)
                {
                    img.raycastTarget = true;
                    if (resetSessionButton.targetGraphic == null) resetSessionButton.targetGraphic = img;
                }
            }

            if (resetButton != null && resetButton != resetSessionButton && resetButton != offsetResetBtn)
            {
                resetButton.onClick.RemoveAllListeners();
                resetButton.onClick.AddListener(ResetSession);
                var btnTxt = resetButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
                var img = resetButton.GetComponent<Image>();
                if (img != null)
                {
                    img.raycastTarget = true;
                    if (resetButton.targetGraphic == null) resetButton.targetGraphic = img;
                }
            }

            if (offsetResetBtn != null)
            {
                offsetResetBtn.onClick.RemoveAllListeners();
                offsetResetBtn.onClick.AddListener(ResetSession);
                TooltipTrigger.SetTooltip(offsetResetBtn.gameObject, "<b>Reset Session</b>\nUnloads motions, resets frame offset to 0, and restores default views.");
                var btnTxt = offsetResetBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTxt != null) btnTxt.raycastTarget = false;
                var img = offsetResetBtn.GetComponent<Image>();
                if (img != null)
                {
                    img.raycastTarget = true;
                    if (offsetResetBtn.targetGraphic == null) offsetResetBtn.targetGraphic = img;
                }
            }
        }

        public void OnTutorialButtonClicked()
        {
            if (tutorialController != null)
            {
                tutorialController.LaunchTutorial(true);
            }
        }

        /// <summary>
        /// Guarantees that the sleek floating Camera View Toolbars (Front, Side, Back, Top, 3/4, Frame, Orbit, Zoom)
        /// exist and are wired on both the Trainee (Left) and Coach (Right) viewports.
        /// </summary>
        public void EnsureCameraViewControls()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                var cGO = GameObject.Find("Canvas");
                if (cGO != null) canvas = cGO.GetComponent<Canvas>();
            }
            if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Transform tHud = (traineeHUD != null) ? traineeHUD.transform : canvas.transform.Find("Trainee_Screen_HUD");
            Transform cHud = (coachHUD != null) ? coachHUD.transform : canvas.transform.Find("Coach_Screen_HUD");

            if (tHud != null && traineeOrbitCam != null)
            {
                CreateOrUpdateCameraToolbar("Toolbar_TraineeCamera", tHud, traineeOrbitCam, isLeft: true);
            }
            if (cHud != null && coachOrbitCam != null)
            {
                CreateOrUpdateCameraToolbar("Toolbar_CoachCamera", cHud, coachOrbitCam, isLeft: false);
            }
        }

        private void CreateOrUpdateCameraToolbar(string name, Transform parent, SplitScreenOrbitCamera orbitCam, bool isLeft)
        {
            if (parent == null || orbitCam == null) return;

            Transform existing = parent.Find(name);
            if (existing != null)
            {
                HealCameraToolbarButtons(existing, orbitCam, isLeft, isLeft ? ModernUITheme.TextAccentCyan : ModernUITheme.TextAccentGold);
                return;
            }

            GameObject barGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            barGO.transform.SetParent(parent, false);

            RectTransform rt = barGO.GetComponent<RectTransform>();
            if (isLeft)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(16f, BottomTimelineDeckHeight + 10f);
            }
            else
            {
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-16f, BottomTimelineDeckHeight + 10f);
            }
            rt.sizeDelta = new Vector2(505f, 30f);

            Image img = barGO.GetComponent<Image>();
            img.color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(barGO, ModernUITheme.ResolveBorder);

            HorizontalLayoutGroup hlg = barGO.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(6, 6, 3, 3);
            hlg.spacing = 4;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            hlg.childAlignment = isLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;

            Color accentCol = isLeft ? ModernUITheme.TextAccentCyan : ModernUITheme.TextAccentGold;

            // Header Tag
            CreateToolbarTag("Tag_Cam", isLeft ? "TRAINEE CAM" : "COACH CAM", barGO.transform, accentCol);

            // Preset Buttons
            CreateToolbarButton("Btn_ViewFront", "FRONT", barGO.transform, 48f, () => SetCameraPreset(orbitCam, CameraViewPreset.Front, "FRONT"));
            CreateToolbarButton("Btn_ViewSide", "SIDE", barGO.transform, 42f, () => SetCameraPreset(orbitCam, CameraViewPreset.Right, "SIDE"));
            CreateToolbarButton("Btn_ViewBack", "BACK", barGO.transform, 44f, () => SetCameraPreset(orbitCam, CameraViewPreset.Back, "BACK"));
            CreateToolbarButton("Btn_ViewTop", "TOP", barGO.transform, 38f, () => SetCameraPreset(orbitCam, CameraViewPreset.Top, "TOP"));
            CreateToolbarButton("Btn_ViewPersp", "3/4", barGO.transform, 34f, () => SetCameraPreset(orbitCam, CameraViewPreset.Perspective, "3/4 PERSPECTIVE"));

            GameObject frameBtnGO = CreateToolbarButton("Btn_Frame", "FRAME", barGO.transform, 66f, () =>
            {
                if (!orbitCam.HasMotionImported())
                {
                    ShowStatus($"Cannot frame {(isLeft ? "Trainee" : "Coach")} camera: No motion clip imported.", ModernUITheme.BtnRecord);
                    return;
                }
                orbitCam.FrameCharacter(true);
                ShowStatus((isLeft ? "Trainee" : "Coach") + " camera framed on athlete", accentCol);
            });
            AttachOrUpdateButtonIcon(frameBtnGO, "icon_frame", ModernUITheme.TextPrimary, "FRAME", ModernUITheme.TextPrimary, 13f, 4f);

            // Quick Rotate buttons
            GameObject rotLeftGO = CreateToolbarButton("Btn_RotLeft", "", barGO.transform, 26f, () =>
            {
                if (!orbitCam.HasMotionImported())
                {
                    ShowStatus($"Cannot rotate {(isLeft ? "Trainee" : "Coach")} camera: No motion clip imported.", ModernUITheme.BtnRecord);
                    return;
                }
                orbitCam.OrbitCamera(-30f, 0f);
            });
            AttachOrUpdateButtonIcon(rotLeftGO, "icon_rot_left", ModernUITheme.TextPrimary, "", ModernUITheme.TextPrimary, 14f, 0f);

            GameObject rotRightGO = CreateToolbarButton("Btn_RotRight", "", barGO.transform, 26f, () =>
            {
                if (!orbitCam.HasMotionImported())
                {
                    ShowStatus($"Cannot rotate {(isLeft ? "Trainee" : "Coach")} camera: No motion clip imported.", ModernUITheme.BtnRecord);
                    return;
                }
                orbitCam.OrbitCamera(30f, 0f);
            });
            AttachOrUpdateButtonIcon(rotRightGO, "icon_rot_right", ModernUITheme.TextPrimary, "", ModernUITheme.TextPrimary, 14f, 0f);

            // Quick Zoom buttons
            CreateToolbarButton("Btn_ZoomIn", "+", barGO.transform, 22f, () =>
            {
                if (!orbitCam.HasMotionImported())
                {
                    ShowStatus($"Cannot zoom {(isLeft ? "Trainee" : "Coach")} camera: No motion clip imported.", ModernUITheme.BtnRecord);
                    return;
                }
                orbitCam.ZoomCamera(-0.4f);
            });
            CreateToolbarButton("Btn_ZoomOut", "-", barGO.transform, 22f, () =>
            {
                if (!orbitCam.HasMotionImported())
                {
                    ShowStatus($"Cannot zoom {(isLeft ? "Trainee" : "Coach")} camera: No motion clip imported.", ModernUITheme.BtnRecord);
                    return;
                }
                orbitCam.ZoomCamera(0.4f);
            });

            // Reposition Hint Text slightly above toolbar if present
            Transform hintT = parent.Find(isLeft ? "Text_TraineeCamHint" : "Text_CoachCamHint");
            if (hintT != null)
            {
                RectTransform hrt = hintT.GetComponent<RectTransform>();
                if (hrt != null)
                {
                    hrt.anchoredPosition = new Vector2(isLeft ? 16f : -16f, BottomTimelineDeckHeight + 45f);
                }
                var tmp = hintT.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.text = "Left/Right Drag: Orbit  •  Mid/Shift+Drag or WASD: Pan  •  Scroll: Zoom  •  [F] Frame  •  [1-5] Views";
                    tmp.raycastTarget = false;
                }
            }
        }

        private void SetCameraPreset(SplitScreenOrbitCamera cam, CameraViewPreset preset, string label)
        {
            if (cam == null) return;
            string role = (cam == traineeOrbitCam) ? "Trainee" : "Coach";
            if (!cam.HasMotionImported())
            {
                ShowStatus($"Cannot change {role} camera view: No motion clip imported.", ModernUITheme.BtnRecord);
                return;
            }
            cam.SetPresetView(preset, smooth: true);
            Color col = (cam == traineeOrbitCam) ? ModernUITheme.TextAccentCyan : ModernUITheme.TextAccentGold;
            ShowStatus(isCamerasSynced ? $"Both Cameras Switched to {label} View" : $"{role} Camera Switched to {label} View", col);
        }

        private static GameObject CreateToolbarTag(string name, string text, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(76f, 24f);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 76f;
            le.preferredHeight = 24f;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = 9;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return go;
        }

        private static GameObject CreateToolbarButton(string name, string label, Transform parent, float width, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            RectTransform rt = btnGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 24f);
            LayoutElement le = btnGO.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 24f;

            Image img = btnGO.GetComponent<Image>();
            img.color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.ResolveBorder);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            if (onClick != null) btn.onClick.AddListener(onClick);

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(btnGO.transform, false);
            RectTransform tr = txtGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font != null) tmp.font = font;
            tmp.text = label;
            tmp.fontSize = 10;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btnGO;
        }

        #endregion

        #region Athlete Height & Head Reference Line

        public void InitAthleteHeights()
        {
            traineeHeightCm = PlayerPrefs.GetFloat(PREF_KEY_TRAINEE_HEIGHT, 175f);
            coachHeightCm = PlayerPrefs.GetFloat(PREF_KEY_COACH_HEIGHT, 180f);
            traineeWeightKg = PlayerPrefs.GetFloat(PREF_KEY_TRAINEE_WEIGHT, 70f);
            coachWeightKg = PlayerPrefs.GetFloat(PREF_KEY_COACH_WEIGHT, 75f);
            traineeAgeYears = PlayerPrefs.GetInt(PREF_KEY_TRAINEE_AGE, 24);
            coachAgeYears = PlayerPrefs.GetInt(PREF_KEY_COACH_AGE, 32);

            // Auto-heal stale boundary test values (100 cm / 250 cm) if left behind in PlayerPrefs
            if (Mathf.Approximately(traineeHeightCm, 100f) && Mathf.Approximately(coachHeightCm, 250f))
            {
                traineeHeightCm = 175f;
                coachHeightCm = 180f;
                PlayerPrefs.SetFloat(PREF_KEY_TRAINEE_HEIGHT, traineeHeightCm);
                PlayerPrefs.SetFloat(PREF_KEY_COACH_HEIGHT, coachHeightCm);
                PlayerPrefs.Save();
            }

            isHeadReferenceLineEnabled = PlayerPrefs.GetInt(PREF_KEY_HEAD_LINE_ENABLED, 1) == 1;

            if (traineeAvatarRoot != null) ApplyAvatarScale(traineeAvatarRoot, traineeAnimator, traineeHeightCm);
            if (coachAvatarRoot != null) ApplyAvatarScale(coachAvatarRoot, coachAnimator, coachHeightCm);

            if (traineeOrbitCam != null) traineeOrbitCam.ApplyHeightFraming(traineeHeightCm / 100f, updateCurrentDistance: true);
            if (coachOrbitCam != null) coachOrbitCam.ApplyHeightFraming(coachHeightCm / 100f, updateCurrentDistance: true);

            UpdateHeightUI();
            UpdateHeadReferenceLine();
        }

        public void ApplyAvatarScale(GameObject avatarRoot, Animator anim, float heightCm)
        {
            if (avatarRoot == null) return;
            float defaultBaseHeight = 1.75f;
            float scale = (heightCm / 100f) / defaultBaseHeight;
            avatarRoot.transform.localScale = new Vector3(scale, scale, scale);
        }

        public Vector3 GetHeadTopWorldPosition(Animator anim, GameObject root, float heightCm)
        {
            float groundY = root != null ? root.transform.position.y : 0f;
            float posX = root != null ? root.transform.position.x : (anim != null && anim == coachAnimator ? 20f : -20f);
            float posZ = root != null ? root.transform.position.z : 0f;

            if (anim != null && root != null && root.activeInHierarchy)
            {
                Transform headBone = anim.GetBoneTransform(HumanBodyBones.Head);
                if (headBone != null)
                {
                    float scale = root.transform.localScale.y;
                    Vector3 crownPos = headBone.position + Vector3.up * (0.12f * scale);
                    // Only use dynamic head bone if it is within reasonable studio bounds
                    if (crownPos.y > groundY + 0.4f &&
                        Mathf.Abs(crownPos.x - posX) < 3.0f &&
                        Mathf.Abs(crownPos.z - posZ) < 3.0f)
                    {
                        return crownPos;
                    }
                }
            }

            return new Vector3(posX, groundY + (heightCm / 100f), posZ);
        }

        public void SetTraineeBiometrics(float heightCm, float weightKg, int ageYears)
        {
            traineeHeightCm = Mathf.Clamp(heightCm, 100f, 250f);
            traineeWeightKg = Mathf.Clamp(weightKg, 30f, 250f);
            traineeAgeYears = Mathf.Clamp(ageYears, 10, 100);

            PlayerPrefs.SetFloat(PREF_KEY_TRAINEE_HEIGHT, traineeHeightCm);
            PlayerPrefs.SetFloat(PREF_KEY_TRAINEE_WEIGHT, traineeWeightKg);
            PlayerPrefs.SetInt(PREF_KEY_TRAINEE_AGE, traineeAgeYears);
            PlayerPrefs.Save();

            if (traineeAvatarRoot != null)
            {
                ApplyAvatarScale(traineeAvatarRoot, traineeAnimator, traineeHeightCm);
            }
            if (traineeOrbitCam != null)
            {
                traineeOrbitCam.ApplyHeightFraming(traineeHeightCm / 100f, updateCurrentDistance: true);
            }
            UpdateHeightUI();
            UpdateHeadReferenceLine();
            float hM = traineeHeightCm / 100f;
            float bmi = (hM > 0.5f) ? (traineeWeightKg / (hM * hM)) : 22f;
            ShowStatus($"Trainee biometrics saved: {traineeHeightCm:F0} cm, {traineeWeightKg:F0} kg, {traineeAgeYears} yrs (BMI {bmi:F1})", ModernUITheme.TextAccentCyan);
        }

        public void SetCoachBiometrics(float heightCm, float weightKg, int ageYears)
        {
            coachHeightCm = Mathf.Clamp(heightCm, 100f, 250f);
            coachWeightKg = Mathf.Clamp(weightKg, 30f, 250f);
            coachAgeYears = Mathf.Clamp(ageYears, 10, 100);

            PlayerPrefs.SetFloat(PREF_KEY_COACH_HEIGHT, coachHeightCm);
            PlayerPrefs.SetFloat(PREF_KEY_COACH_WEIGHT, coachWeightKg);
            PlayerPrefs.SetInt(PREF_KEY_COACH_AGE, coachAgeYears);
            PlayerPrefs.Save();

            if (coachAvatarRoot != null)
            {
                ApplyAvatarScale(coachAvatarRoot, coachAnimator, coachHeightCm);
            }
            if (coachOrbitCam != null)
            {
                coachOrbitCam.ApplyHeightFraming(coachHeightCm / 100f, updateCurrentDistance: true);
            }
            UpdateHeightUI();
            UpdateHeadReferenceLine();
            float hM = coachHeightCm / 100f;
            float bmi = (hM > 0.5f) ? (coachWeightKg / (hM * hM)) : 22f;
            ShowStatus($"Coach benchmark biometrics saved: {coachHeightCm:F0} cm, {coachWeightKg:F0} kg, {coachAgeYears} yrs (BMI {bmi:F1})", ModernUITheme.TextAccentGold);
        }

        public void SetTraineeHeight(float heightCm)
        {
            SetTraineeBiometrics(heightCm, traineeWeightKg, traineeAgeYears);
        }

        public void SetCoachHeight(float heightCm)
        {
            SetCoachBiometrics(heightCm, coachWeightKg, coachAgeYears);
        }

        public void SetTraineeWeight(float weightKg)
        {
            SetTraineeBiometrics(traineeHeightCm, weightKg, traineeAgeYears);
        }

        public void SetCoachWeight(float weightKg)
        {
            SetCoachBiometrics(coachHeightCm, weightKg, coachAgeYears);
        }

        public void SetTraineeAge(int ageYears)
        {
            SetTraineeBiometrics(traineeHeightCm, traineeWeightKg, ageYears);
        }

        public void SetCoachAge(int ageYears)
        {
            SetCoachBiometrics(coachHeightCm, coachWeightKg, ageYears);
        }

        public void ToggleHeadReferenceLine()
        {
            isHeadReferenceLineEnabled = !isHeadReferenceLineEnabled;
            PlayerPrefs.SetInt(PREF_KEY_HEAD_LINE_ENABLED, isHeadReferenceLineEnabled ? 1 : 0);
            PlayerPrefs.Save();

            UpdateHeightUI();
            UpdateHeadReferenceLine();
            ShowStatus(isHeadReferenceLineEnabled ? "Head Comparison Reference Line: Enabled" : "Head Comparison Reference Line: Concealed",
                       isHeadReferenceLineEnabled ? ModernUITheme.TextAccentRuby : ModernUITheme.TextSecondary);
        }

        public void OpenBiometricsPopup(SplitScreenTargetSide side) => OpenHeightPopup(side);
        public void CloseBiometricsPopup() => CloseHeightPopup();
        public void SaveBiometricsFromPopup() => SaveHeightFromPopup();

        public void OpenHeightPopup(SplitScreenTargetSide side)
        {
            currentEditingHeightSide = side;
            EnsureHeightControls();

            if (heightInputPopup != null)
            {
                heightInputPopup.SetActive(true);
                heightInputPopup.transform.SetAsLastSibling();
                RepairPopupLayout(heightInputPopup.transform);

                if (heightPopupTitleText != null)
                {
                    heightPopupTitleText.text = (side == SplitScreenTargetSide.Trainee) ? "SET TRAINEE BIOMETRICS" : "SET COACH BIOMETRICS";
                    heightPopupTitleText.color = (side == SplitScreenTargetSide.Trainee) ? ModernUITheme.TextAccentCyan : ModernUITheme.TextAccentGold;
                }

                float curHeight = (side == SplitScreenTargetSide.Trainee) ? traineeHeightCm : coachHeightCm;
                float curWeight = (side == SplitScreenTargetSide.Trainee) ? traineeWeightKg : coachWeightKg;
                int curAge = (side == SplitScreenTargetSide.Trainee) ? traineeAgeYears : coachAgeYears;

                if (heightInputField != null)
                {
                    heightInputField.text = Mathf.RoundToInt(curHeight).ToString();
                }
                if (weightInputField != null)
                {
                    weightInputField.text = Mathf.RoundToInt(curWeight).ToString();
                }
                if (ageInputField != null)
                {
                    ageInputField.text = curAge.ToString();
                }

                UpdatePopupBMI();

                if (heightInputField != null)
                {
                    heightInputField.Select();
                    heightInputField.ActivateInputField();
                }
            }
        }

        public void CloseHeightPopup()
        {
            if (heightInputPopup != null)
            {
                heightInputPopup.SetActive(false);
            }
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
        }

        public void SaveHeightFromPopup()
        {
            float heightVal = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeHeightCm : coachHeightCm;
            float weightVal = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeWeightKg : coachWeightKg;
            int ageVal = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeAgeYears : coachAgeYears;

            if (heightInputField != null && float.TryParse(heightInputField.text, out float hParsed))
            {
                heightVal = hParsed;
            }
            if (weightInputField != null && float.TryParse(weightInputField.text, out float wParsed))
            {
                weightVal = wParsed;
            }
            if (ageInputField != null && int.TryParse(ageInputField.text, out int aParsed))
            {
                ageVal = aParsed;
            }

            if (currentEditingHeightSide == SplitScreenTargetSide.Trainee)
            {
                SetTraineeBiometrics(heightVal, weightVal, ageVal);
            }
            else
            {
                SetCoachBiometrics(heightVal, weightVal, ageVal);
            }

            CloseHeightPopup();
        }

        public void AdjustPopupHeight(float deltaCm)
        {
            if (heightInputField == null) return;
            if (float.TryParse(heightInputField.text, out float val))
            {
                val = Mathf.Clamp(val + deltaCm, 100f, 250f);
                heightInputField.text = Mathf.RoundToInt(val).ToString();
            }
            else
            {
                float baseVal = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeHeightCm : coachHeightCm;
                float newVal = Mathf.Clamp(baseVal + deltaCm, 100f, 250f);
                heightInputField.text = Mathf.RoundToInt(newVal).ToString();
            }
            UpdatePopupBMI();
        }

        public void AdjustPopupWeight(float deltaKg)
        {
            if (weightInputField == null) return;
            if (float.TryParse(weightInputField.text, out float val))
            {
                val = Mathf.Clamp(val + deltaKg, 30f, 250f);
                weightInputField.text = Mathf.RoundToInt(val).ToString();
            }
            else
            {
                float baseVal = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeWeightKg : coachWeightKg;
                float newVal = Mathf.Clamp(baseVal + deltaKg, 30f, 250f);
                weightInputField.text = Mathf.RoundToInt(newVal).ToString();
            }
            UpdatePopupBMI();
        }

        public void AdjustPopupAge(int deltaYears)
        {
            if (ageInputField == null) return;
            if (int.TryParse(ageInputField.text, out int val))
            {
                val = Mathf.Clamp(val + deltaYears, 10, 100);
                ageInputField.text = val.ToString();
            }
            else
            {
                int baseVal = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeAgeYears : coachAgeYears;
                int newVal = Mathf.Clamp(baseVal + deltaYears, 10, 100);
                ageInputField.text = newVal.ToString();
            }
            UpdatePopupBMI();
        }

        public void UpdatePopupBMI()
        {
            if (biometricsBmiText == null) return;

            float h = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeHeightCm : coachHeightCm;
            float w = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeWeightKg : coachWeightKg;
            int a = (currentEditingHeightSide == SplitScreenTargetSide.Trainee) ? traineeAgeYears : coachAgeYears;

            if (heightInputField != null && float.TryParse(heightInputField.text, out float parsedH)) h = parsedH;
            if (weightInputField != null && float.TryParse(weightInputField.text, out float parsedW)) w = parsedW;
            if (ageInputField != null && int.TryParse(ageInputField.text, out int parsedA)) a = parsedA;

            h = Mathf.Clamp(h, 100f, 250f);
            w = Mathf.Clamp(w, 30f, 250f);
            a = Mathf.Clamp(a, 10, 100);

            float hM = h / 100f;
            float bmi = (hM > 0.5f) ? (w / (hM * hM)) : 22f;

            string category;
            string colorHex;
            if (bmi < 18.5f)
            {
                category = "Underweight";
                colorHex = "#38BDF8"; // Cyan
            }
            else if (bmi < 25.0f)
            {
                category = "Normal / Healthy";
                colorHex = "#34D399"; // Mint
            }
            else if (bmi < 30.0f)
            {
                category = "Overweight";
                colorHex = "#FBBF24"; // Amber
            }
            else
            {
                category = "High BMI";
                colorHex = "#F87171"; // Ruby
            }

            biometricsBmiText.text = $"<b>BMI:</b> <color={colorHex}>{bmi:F1} kg/m²</color> ({category})  •  <b>Age:</b> {a} yrs  •  <b>Height:</b> {h:F0} cm";
        }

        public void UpdateHeightUI()
        {
            if (traineeHeightButtonText != null)
            {
                traineeHeightButtonText.text = $"HEIGHT: {traineeHeightCm:F0} cm  |  {traineeWeightKg:F0} kg  |  {traineeAgeYears} yr";
            }
            if (coachHeightButtonText != null)
            {
                coachHeightButtonText.text = $"HEIGHT: {coachHeightCm:F0} cm  |  {coachWeightKg:F0} kg  |  {coachAgeYears} yr";
            }
            if (toggleHeadLineButtonText != null)
            {
                toggleHeadLineButtonText.text = isHeadReferenceLineEnabled ? "HEAD LINE: ON" : "HEAD LINE: OFF";
            }
            if (biometricsButtonText != null)
            {
                biometricsButtonText.text = "BIOMETRICS [B]";
            }
        }

        public void UpdateHeadReferenceLine()
        {
            if (coachHeadReferenceLine == null && traineeHeadReferenceLine == null && headReferenceLine == null) return;

            bool hasCoach = (coachFrames != null && coachFrames.Count > 0) || currentCoachClip != null;
            bool hasTrainee = (traineeFrames != null && traineeFrames.Count > 0) || currentTraineeClip != null;

            // The headline will only appear when a motion is loaded for either screen
            bool shouldCoachBeVisible = isHeadReferenceLineEnabled && hasCoach;
            bool shouldTraineeBeVisible = isHeadReferenceLineEnabled && hasTrainee;

            if (coachHeadReferenceLine != null)
            {
                if (coachHeadReferenceLine.gameObject.activeSelf != shouldCoachBeVisible)
                {
                    coachHeadReferenceLine.gameObject.SetActive(shouldCoachBeVisible);
                }
            }

            if (traineeHeadReferenceLine != null)
            {
                if (traineeHeadReferenceLine.gameObject.activeSelf != shouldTraineeBeVisible)
                {
                    traineeHeadReferenceLine.gameObject.SetActive(shouldTraineeBeVisible);
                }
            }

            // Backwards compatibility for single legacy headReferenceLine
            if (headReferenceLine != null && headReferenceLine != coachHeadReferenceLine && headReferenceLine != traineeHeadReferenceLine)
            {
                bool legacyVisible = isHeadReferenceLineEnabled && (hasCoach || hasTrainee);
                if (headReferenceLine.gameObject.activeSelf != legacyVisible)
                {
                    headReferenceLine.gameObject.SetActive(legacyVisible);
                }
            }

            Vector3 coachHeadPos = GetHeadTopWorldPosition(coachAnimator, coachAvatarRoot, coachHeightCm);
            Vector3 traineeHeadPos = GetHeadTopWorldPosition(traineeAnimator, traineeAvatarRoot, traineeHeightCm);

            float diffCm = (traineeHeadPos.y - coachHeadPos.y) * 100f;
            string sign = diffCm >= 0 ? "+" : "";

            if (coachHeadReferenceLineText != null)
            {
                coachHeadReferenceLineText.text = $"━ COACH HEAD REF: {coachHeightCm:F0} cm ━";
            }

            if (traineeHeadReferenceLineText != null)
            {
                if (hasCoach)
                {
                    traineeHeadReferenceLineText.text = $"━ TRAINEE HEAD REF: {traineeHeightCm:F0} cm  (Δ {sign}{diffCm:F1} cm) ━";
                }
                else
                {
                    traineeHeadReferenceLineText.text = $"━ TRAINEE HEAD REF: {traineeHeightCm:F0} cm ━";
                }
            }

            if (headReferenceLineText != null && headReferenceLineText != coachHeadReferenceLineText && headReferenceLineText != traineeHeadReferenceLineText)
            {
                headReferenceLineText.text = $"━ COACH HEAD REF: {coachHeightCm:F0} cm  |  TRAINEE: {traineeHeightCm:F0} cm  (Δ {sign}{diffCm:F1} cm) ━";
            }

            Canvas canvas = (coachHeadReferenceLine != null ? coachHeadReferenceLine.GetComponentInParent<Canvas>() : null)
                            ?? (traineeHeadReferenceLine != null ? traineeHeadReferenceLine.GetComponentInParent<Canvas>() : null)
                            ?? (headReferenceLine != null ? headReferenceLine.GetComponentInParent<Canvas>() : null);
            RectTransform canvasRect = canvas != null ? canvas.GetComponent<RectTransform>() : null;
            float canvasHeight = (canvasRect != null && canvasRect.rect.height > 0) ? canvasRect.rect.height : 1080f;

            // Project Coach head position to Coach screen (right viewport: 0.5 to 1.0)
            if (coachHeadReferenceLine != null)
            {
                Camera coachCam = coachCamera != null ? coachCamera : (Camera.main != null ? Camera.main : traineeCamera);
                if (coachCam != null)
                {
                    Vector3 coachVp = coachCam.WorldToViewportPoint(coachHeadPos);
                    if (coachVp.z < 0.1f || coachVp.y < 0.05f || coachVp.y > 0.95f)
                    {
                        Vector3 fallbackPos = new Vector3(
                            coachAvatarRoot != null ? coachAvatarRoot.transform.position.x : 20f,
                            (coachAvatarRoot != null ? coachAvatarRoot.transform.position.y : 0f) + (coachHeightCm / 100f),
                            coachAvatarRoot != null ? coachAvatarRoot.transform.position.z : 0f);
                        coachVp = coachCam.WorldToViewportPoint(fallbackPos);
                    }

                    float clampedVpY = (coachVp.z >= 0.1f) ? Mathf.Clamp(coachVp.y, 0.08f, 0.92f) : 0.72f;
                    float lineY = clampedVpY * canvasHeight;
                    coachHeadReferenceLine.anchoredPosition = new Vector2(0f, lineY);
                }
            }

            // Project Trainee head position to Trainee screen (left viewport: 0.0 to 0.5)
            if (traineeHeadReferenceLine != null)
            {
                Camera traineeCam = traineeCamera != null ? traineeCamera : (Camera.main != null ? Camera.main : coachCamera);
                if (traineeCam != null)
                {
                    Vector3 traineeVp = traineeCam.WorldToViewportPoint(traineeHeadPos);
                    if (traineeVp.z < 0.1f || traineeVp.y < 0.05f || traineeVp.y > 0.95f)
                    {
                        Vector3 fallbackPos = new Vector3(
                            traineeAvatarRoot != null ? traineeAvatarRoot.transform.position.x : -20f,
                            (traineeAvatarRoot != null ? traineeAvatarRoot.transform.position.y : 0f) + (traineeHeightCm / 100f),
                            traineeAvatarRoot != null ? traineeAvatarRoot.transform.position.z : 0f);
                        traineeVp = traineeCam.WorldToViewportPoint(fallbackPos);
                    }

                    float clampedVpY = (traineeVp.z >= 0.1f) ? Mathf.Clamp(traineeVp.y, 0.08f, 0.92f) : 0.72f;
                    float lineY = clampedVpY * canvasHeight;
                    traineeHeadReferenceLine.anchoredPosition = new Vector2(0f, lineY);
                }
            }

            // Fallback for single legacy reference line
            if (headReferenceLine != null && headReferenceLine != coachHeadReferenceLine && headReferenceLine != traineeHeadReferenceLine)
            {
                Camera refCam = coachCamera ?? traineeCamera ?? Camera.main;
                if (refCam != null)
                {
                    Vector3 vpPoint = refCam.WorldToViewportPoint(coachHeadPos);
                    if (vpPoint.z < 0.1f || vpPoint.y < 0.05f || vpPoint.y > 0.95f)
                    {
                        Vector3 fallbackPos = new Vector3(
                            coachAvatarRoot != null ? coachAvatarRoot.transform.position.x : 20f,
                            (coachAvatarRoot != null ? coachAvatarRoot.transform.position.y : 0f) + (coachHeightCm / 100f),
                            coachAvatarRoot != null ? coachAvatarRoot.transform.position.z : 0f);
                        vpPoint = refCam.WorldToViewportPoint(fallbackPos);
                    }
                    float clampedVpY = (vpPoint.z >= 0.1f) ? Mathf.Clamp(vpPoint.y, 0.08f, 0.92f) : 0.72f;
                    headReferenceLine.anchoredPosition = new Vector2(0f, clampedVpY * canvasHeight);
                }
            }
        }

        public void EnsureHeightControls()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                var cGO = GameObject.Find("Canvas");
                if (cGO != null) canvas = cGO.GetComponent<Canvas>();
            }
            if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            // 1. Trainee Height & Biometrics Button in Trainee_InfoCard
            if (traineeHeightButton == null)
            {
                Transform tCard = null;
                if (traineeHUD != null) tCard = traineeHUD.transform.Find("Trainee_InfoCard");
                if (tCard == null)
                {
                    var go = GameObject.Find("Trainee_InfoCard");
                    if (go != null) tCard = go.transform;
                }

                if (tCard != null)
                {
                    Transform existing = tCard.Find("Btn_TraineeHeight");
                    if (existing != null)
                    {
                        traineeHeightButton = existing.GetComponent<Button>();
                        traineeHeightButtonText = existing.GetComponentInChildren<TextMeshProUGUI>();
                    }
                    else
                    {
                        // Expand card height to accommodate height button cleanly
                        RectTransform tcRect = tCard.GetComponent<RectTransform>();
                        if (tcRect != null && tcRect.sizeDelta.y < 134f)
                        {
                            tcRect.sizeDelta = new Vector2(tcRect.sizeDelta.x, 134f);
                        }

                        GameObject btnGO = new GameObject("Btn_TraineeHeight", typeof(RectTransform), typeof(Image), typeof(Button));
                        btnGO.transform.SetParent(tCard, false);
                        RectTransform rt = btnGO.GetComponent<RectTransform>();
                        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
                        rt.anchoredPosition = new Vector2(0f, 36f);
                        rt.sizeDelta = new Vector2(316f, 22f);

                        Image img = btnGO.GetComponent<Image>();
                        img.color = ModernUITheme.ResolveCardBg;
                        ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.TextAccentCyan);

                        GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                        txtGO.transform.SetParent(btnGO.transform, false);
                        RectTransform tr = txtGO.GetComponent<RectTransform>();
                        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                        tr.offsetMin = tr.offsetMax = Vector2.zero;
                        TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                        tmp.text = $"HEIGHT: {traineeHeightCm:F0} cm  |  {traineeWeightKg:F0} kg  |  {traineeAgeYears} yr";
                        tmp.fontSize = 10;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.color = ModernUITheme.TextAccentCyan;
                        tmp.alignment = TextAlignmentOptions.Center;

                        traineeHeightButton = btnGO.GetComponent<Button>();
                        traineeHeightButtonText = tmp;
                    }
                }
            }

            if (traineeHeightButton != null)
            {
                traineeHeightButton.onClick.RemoveAllListeners();
                traineeHeightButton.onClick.AddListener(() => OpenHeightPopup(SplitScreenTargetSide.Trainee));
                TooltipTrigger.SetTooltip(traineeHeightButton.gameObject, "<b>Athlete Biometrics [B]</b>\nClick to set trainee weight, age, and height to calibrate kinematic scaling and analysis.");
            }

            // 2. Coach Height & Biometrics Button in Coach_InfoCard
            if (coachHeightButton == null)
            {
                Transform cCard = null;
                if (coachHUD != null) cCard = coachHUD.transform.Find("Coach_InfoCard");
                if (cCard == null)
                {
                    var go = GameObject.Find("Coach_InfoCard");
                    if (go != null) cCard = go.transform;
                }

                if (cCard != null)
                {
                    Transform existing = cCard.Find("Btn_CoachHeight");
                    if (existing != null)
                    {
                        coachHeightButton = existing.GetComponent<Button>();
                        coachHeightButtonText = existing.GetComponentInChildren<TextMeshProUGUI>();
                    }
                    else
                    {
                        // Expand card height to accommodate height button cleanly
                        RectTransform ccRect = cCard.GetComponent<RectTransform>();
                        if (ccRect != null && ccRect.sizeDelta.y < 134f)
                        {
                            ccRect.sizeDelta = new Vector2(ccRect.sizeDelta.x, 134f);
                        }

                        GameObject btnGO = new GameObject("Btn_CoachHeight", typeof(RectTransform), typeof(Image), typeof(Button));
                        btnGO.transform.SetParent(cCard, false);
                        RectTransform rt = btnGO.GetComponent<RectTransform>();
                        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
                        rt.anchoredPosition = new Vector2(0f, 36f);
                        rt.sizeDelta = new Vector2(326f, 22f);

                        Image img = btnGO.GetComponent<Image>();
                        img.color = ModernUITheme.ResolveCardBg;
                        ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.TextAccentGold);

                        GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                        txtGO.transform.SetParent(btnGO.transform, false);
                        RectTransform tr = txtGO.GetComponent<RectTransform>();
                        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                        tr.offsetMin = tr.offsetMax = Vector2.zero;
                        TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                        tmp.text = $"HEIGHT: {coachHeightCm:F0} cm  |  {coachWeightKg:F0} kg  |  {coachAgeYears} yr";
                        tmp.fontSize = 10;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.color = ModernUITheme.TextAccentGold;
                        tmp.alignment = TextAlignmentOptions.Center;

                        coachHeightButton = btnGO.GetComponent<Button>();
                        coachHeightButtonText = tmp;
                    }
                }
            }

            if (coachHeightButton != null)
            {
                coachHeightButton.onClick.RemoveAllListeners();
                coachHeightButton.onClick.AddListener(() => OpenHeightPopup(SplitScreenTargetSide.Coach));
                TooltipTrigger.SetTooltip(coachHeightButton.gameObject, "<b>Coach Benchmark Biometrics</b>\nClick to set coach benchmark weight, age, and height to calibrate comparison line.");
            }

            // 3. Top Navbar Biometrics Button
            if (biometricsButton == null && topNavbar != null)
            {
                Transform rightControls = topNavbar.transform.Find("Right_Controls");
                if (rightControls != null)
                {
                    Transform existing = rightControls.Find("Btn_AthleteBiometrics");
                    if (existing != null)
                    {
                        biometricsButton = existing.GetComponent<Button>();
                        biometricsButtonText = existing.GetComponentInChildren<TextMeshProUGUI>();
                    }
                    else
                    {
                        RectTransform rcRect = rightControls.GetComponent<RectTransform>();
                        if (rcRect != null && rcRect.sizeDelta.x < 980f)
                        {
                            rcRect.sizeDelta = new Vector2(980f, 36f);
                        }

                        GameObject btnGO = new GameObject("Btn_AthleteBiometrics", typeof(RectTransform), typeof(Image), typeof(Button));
                        btnGO.transform.SetParent(rightControls, false);
                        btnGO.transform.SetSiblingIndex(1); // Position next to Tutorial
                        RectTransform rt = btnGO.GetComponent<RectTransform>();
                        rt.sizeDelta = new Vector2(130f, 30f);

                        Image img = btnGO.GetComponent<Image>();
                        img.color = ModernUITheme.ResolveCardBg;
                        ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.TextAccentCyan);

                        GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                        txtGO.transform.SetParent(btnGO.transform, false);
                        RectTransform tr = txtGO.GetComponent<RectTransform>();
                        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                        tr.offsetMin = tr.offsetMax = Vector2.zero;
                        TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                        tmp.text = "BIOMETRICS [B]";
                        tmp.fontSize = 11;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.color = ModernUITheme.TextAccentCyan;
                        tmp.alignment = TextAlignmentOptions.Center;

                        biometricsButton = btnGO.GetComponent<Button>();
                        biometricsButtonText = tmp;
                    }
                }
            }

            if (biometricsButton != null)
            {
                biometricsButton.onClick.RemoveAllListeners();
                biometricsButton.onClick.AddListener(() => OpenHeightPopup(lastClickedSide));
                TooltipTrigger.SetTooltip(biometricsButton.gameObject, "<b>Athlete Biometrics [B]</b>\nOpens the modal pop-up to input athlete weight, age, and height.");
            }

            // 4. Toggle Head Reference Line Button in Top Navbar
            if (toggleHeadLineButton == null && topNavbar != null)
            {
                Transform rightControls = topNavbar.transform.Find("Right_Controls");
                if (rightControls != null)
                {
                    Transform existing = rightControls.Find("Btn_ToggleHeadLine");
                    if (existing != null)
                    {
                        toggleHeadLineButton = existing.GetComponent<Button>();
                        toggleHeadLineButtonText = existing.GetComponentInChildren<TextMeshProUGUI>();
                    }
                    else
                    {
                        RectTransform rcRect = rightControls.GetComponent<RectTransform>();
                        if (rcRect != null && rcRect.sizeDelta.x < 980f)
                        {
                            rcRect.sizeDelta = new Vector2(980f, 36f);
                        }

                        GameObject btnGO = new GameObject("Btn_ToggleHeadLine", typeof(RectTransform), typeof(Image), typeof(Button));
                        btnGO.transform.SetParent(rightControls, false);
                        btnGO.transform.SetSiblingIndex(3);
                        RectTransform rt = btnGO.GetComponent<RectTransform>();
                        rt.sizeDelta = new Vector2(145f, 30f);

                        Image img = btnGO.GetComponent<Image>();
                        img.color = ModernUITheme.ResolveCardBg;
                        ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.TextAccentRuby);

                        GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                        txtGO.transform.SetParent(btnGO.transform, false);
                        RectTransform tr = txtGO.GetComponent<RectTransform>();
                        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                        tr.offsetMin = tr.offsetMax = Vector2.zero;
                        TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                        tmp.text = isHeadReferenceLineEnabled ? "HEAD LINE: ON" : "HEAD LINE: OFF";
                        tmp.fontSize = 11;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.color = ModernUITheme.TextPrimary;
                        tmp.alignment = TextAlignmentOptions.Center;

                        toggleHeadLineButton = btnGO.GetComponent<Button>();
                        toggleHeadLineButtonText = tmp;
                    }
                }
            }

            if (toggleHeadLineButton != null)
            {
                toggleHeadLineButton.onClick.RemoveAllListeners();
                toggleHeadLineButton.onClick.AddListener(ToggleHeadReferenceLine);
                TooltipTrigger.SetTooltip(toggleHeadLineButton.gameObject, "<b>Head Reference Line [R]</b>\nToggles the red horizontal head alignment reference line across both split viewports.");
            }

            // 5. Ensure Head Reference Line
            EnsureHeadReferenceLine(canvas);

            // 6. Ensure Biometrics (Weight, Age, Height) Input Pop-up Modal
            EnsureHeightInputPopup(canvas);
            if (heightInputPopup != null)
            {
                RepairPopupLayout(heightInputPopup.transform);
            }

            UpdateHeightUI();
        }

        private void EnsureHeadReferenceLine(Canvas canvas)
        {
            if (canvas == null) return;

            // Remove legacy single reference line if it exists
            Transform legacy = canvas.transform.Find("SplitScreen_HeadReferenceLine");
            if (legacy != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(legacy.gameObject);
                }
                else
                {
                    DestroyImmediate(legacy.gameObject);
                }
            }

            // 1. Ensure Coach Head Reference Line (Right Screen: anchorMin x=0.5, anchorMax x=1.0)
            if (coachHeadReferenceLine == null)
            {
                Transform existingCoach = canvas.transform.Find("SplitScreen_CoachHeadReferenceLine");
                if (existingCoach != null)
                {
                    coachHeadReferenceLine = existingCoach.GetComponent<RectTransform>();
                    coachHeadReferenceLineText = existingCoach.GetComponentInChildren<TextMeshProUGUI>();
                }
                else
                {
                    GameObject lineCoachGO = new GameObject("SplitScreen_CoachHeadReferenceLine", typeof(RectTransform), typeof(Image));
                    lineCoachGO.transform.SetParent(canvas.transform, false);
                    RectTransform rt = lineCoachGO.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(0f, 2.5f);
                    rt.anchoredPosition = new Vector2(0f, 600f);

                    Image img = lineCoachGO.GetComponent<Image>();
                    img.color = new Color(0.96f, 0.22f, 0.22f, 0.95f);
                    img.raycastTarget = false;

                    GameObject badgeGO = new GameObject("Badge_ReferenceLabel", typeof(RectTransform), typeof(Image));
                    badgeGO.transform.SetParent(lineCoachGO.transform, false);
                    RectTransform brt = badgeGO.GetComponent<RectTransform>();
                    brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
                    brt.anchoredPosition = new Vector2(0f, 15f);
                    brt.sizeDelta = new Vector2(250f, 22f);

                    Image bImg = badgeGO.GetComponent<Image>();
                    bImg.color = new Color(0.08f, 0.10f, 0.14f, 0.92f);
                    ModernUITheme.ApplyCardOutline(badgeGO, new Color(0.96f, 0.22f, 0.22f, 0.70f));

                    GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtGO.transform.SetParent(badgeGO.transform, false);
                    RectTransform tr = txtGO.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                    tr.offsetMin = tr.offsetMax = Vector2.zero;
                    TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                    tmp.text = $"━ COACH HEAD REF: {coachHeightCm:F0} cm ━";
                    tmp.fontSize = 10;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = ModernUITheme.TextPrimary;

                    coachHeadReferenceLine = rt;
                    coachHeadReferenceLineText = tmp;
                }
            }

            // 2. Ensure Trainee Head Reference Line (Left Screen: anchorMin x=0.0, anchorMax x=0.5)
            if (traineeHeadReferenceLine == null)
            {
                Transform existingTrainee = canvas.transform.Find("SplitScreen_TraineeHeadReferenceLine");
                if (existingTrainee != null)
                {
                    traineeHeadReferenceLine = existingTrainee.GetComponent<RectTransform>();
                    traineeHeadReferenceLineText = existingTrainee.GetComponentInChildren<TextMeshProUGUI>();
                }
                else
                {
                    GameObject lineTraineeGO = new GameObject("SplitScreen_TraineeHeadReferenceLine", typeof(RectTransform), typeof(Image));
                    lineTraineeGO.transform.SetParent(canvas.transform, false);
                    RectTransform rt = lineTraineeGO.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0.5f, 0f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(0f, 2.5f);
                    rt.anchoredPosition = new Vector2(0f, 600f);

                    Image img = lineTraineeGO.GetComponent<Image>();
                    img.color = new Color(0.96f, 0.22f, 0.22f, 0.95f);
                    img.raycastTarget = false;

                    GameObject badgeGO = new GameObject("Badge_ReferenceLabel", typeof(RectTransform), typeof(Image));
                    badgeGO.transform.SetParent(lineTraineeGO.transform, false);
                    RectTransform brt = badgeGO.GetComponent<RectTransform>();
                    brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
                    brt.anchoredPosition = new Vector2(0f, 15f);
                    brt.sizeDelta = new Vector2(280f, 22f);

                    Image bImg = badgeGO.GetComponent<Image>();
                    bImg.color = new Color(0.08f, 0.10f, 0.14f, 0.92f);
                    ModernUITheme.ApplyCardOutline(badgeGO, new Color(0.96f, 0.22f, 0.22f, 0.70f));

                    GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtGO.transform.SetParent(badgeGO.transform, false);
                    RectTransform tr = txtGO.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                    tr.offsetMin = tr.offsetMax = Vector2.zero;
                    TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                    tmp.text = $"━ TRAINEE HEAD REF: {traineeHeightCm:F0} cm ━";
                    tmp.fontSize = 10;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = ModernUITheme.TextPrimary;

                    traineeHeadReferenceLine = rt;
                    traineeHeadReferenceLineText = tmp;
                }
            }

            // Backward compatibility
            headReferenceLine = coachHeadReferenceLine;
            headReferenceLineText = coachHeadReferenceLineText;

            UpdateHeadReferenceLine();
        }

        private void EnsureHeightInputPopup(Canvas canvas)
        {
            if (heightInputPopup == null && canvas != null)
            {
                Transform existing = canvas.transform.Find("Height_Input_Popup");
                if (existing != null)
                {
                    heightInputPopup = existing.gameObject;
                    BindHeightPopupReferences(existing);
                }
                else
                {
                    // Full-screen overlay blocker
                    GameObject overlayGO = new GameObject("Height_Input_Popup", typeof(RectTransform), typeof(Image));
                    overlayGO.transform.SetParent(canvas.transform, false);
                    RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
                    ovRect.anchorMin = Vector2.zero;
                    ovRect.anchorMax = Vector2.one;
                    ovRect.offsetMin = ovRect.offsetMax = Vector2.zero;

                    Image ovImg = overlayGO.GetComponent<Image>();
                    ovImg.color = new Color(0f, 0f, 0f, 0.65f);
                    ovImg.raycastTarget = true;

                    // Centered modal card
                    GameObject cardGO = new GameObject("Popup_Card", typeof(RectTransform), typeof(Image));
                    cardGO.transform.SetParent(overlayGO.transform, false);
                    RectTransform cRect = cardGO.GetComponent<RectTransform>();
                    cRect.anchorMin = cRect.anchorMax = cRect.pivot = new Vector2(0.5f, 0.5f);
                    cRect.sizeDelta = new Vector2(480f, 440f);

                    Image cImg = cardGO.GetComponent<Image>();
                    cImg.color = ModernUITheme.ResolvePanelBg;
                    ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

                    // Header Row
                    GameObject headerGO = new GameObject("Header_Row", typeof(RectTransform));
                    headerGO.transform.SetParent(cardGO.transform, false);
                    RectTransform hRect = headerGO.GetComponent<RectTransform>();
                    hRect.anchorMin = new Vector2(0f, 1f);
                    hRect.anchorMax = new Vector2(1f, 1f);
                    hRect.pivot = new Vector2(0.5f, 1f);
                    hRect.anchoredPosition = new Vector2(0f, -8f);
                    hRect.sizeDelta = new Vector2(-28f, 30f);

                    GameObject titleGO = new GameObject("Text_Title", typeof(RectTransform), typeof(TextMeshProUGUI));
                    titleGO.transform.SetParent(headerGO.transform, false);
                    RectTransform titRect = titleGO.GetComponent<RectTransform>();
                    titRect.anchorMin = Vector2.zero; titRect.anchorMax = Vector2.one;
                    titRect.offsetMin = titRect.offsetMax = Vector2.zero;
                    TextMeshProUGUI titTMP = titleGO.GetComponent<TextMeshProUGUI>();
                    titTMP.text = "SET ATHLETE BIOMETRICS";
                    titTMP.fontSize = 13;
                    titTMP.fontStyle = FontStyles.Bold;
                    titTMP.color = ModernUITheme.TextAccentCyan;
                    titTMP.alignment = TextAlignmentOptions.MidlineLeft;
                    heightPopupTitleText = titTMP;

                    // Close Button
                    GameObject closeBtnGO = new GameObject("Btn_Close", typeof(RectTransform), typeof(Image), typeof(Button));
                    closeBtnGO.transform.SetParent(headerGO.transform, false);
                    RectTransform clRect = closeBtnGO.GetComponent<RectTransform>();
                    clRect.anchorMin = clRect.anchorMax = clRect.pivot = new Vector2(1f, 0.5f);
                    clRect.sizeDelta = new Vector2(24f, 24f);
                    Image clImg = closeBtnGO.GetComponent<Image>();
                    clImg.color = ModernUITheme.ResolveCardBg;
                    ModernUITheme.ApplyButtonOutline(closeBtnGO, ModernUITheme.ResolveBorder);
                    AttachOrUpdateButtonIcon(closeBtnGO, "icon_close", ModernUITheme.TextSecondary, "", ModernUITheme.TextSecondary, 12f, 0f);
                    heightPopupCloseBtn = closeBtnGO.GetComponent<Button>();

                    // Prompt description
                    GameObject descGO = new GameObject("Text_Desc", typeof(RectTransform), typeof(TextMeshProUGUI));
                    descGO.transform.SetParent(cardGO.transform, false);
                    RectTransform dRect = descGO.GetComponent<RectTransform>();
                    dRect.anchorMin = new Vector2(0f, 1f); dRect.anchorMax = new Vector2(1f, 1f);
                    dRect.pivot = new Vector2(0.5f, 1f);
                    dRect.anchoredPosition = new Vector2(0f, -40f);
                    dRect.sizeDelta = new Vector2(-28f, 20f);
                    TextMeshProUGUI dTMP = descGO.GetComponent<TextMeshProUGUI>();
                    dTMP.text = "Input weight, age, and height to calibrate kinematic scaling & biomechanics:";
                    dTMP.fontSize = 11;
                    dTMP.color = ModernUITheme.TextSecondary;
                    dTMP.alignment = TextAlignmentOptions.Center;

                    // Section 1: HEIGHT (cm)
                    CreatePopupBiometricSection(
                        "Height_Section",
                        "BODY HEIGHT (cm)",
                        "icon_biometric_height",
                        ModernUITheme.TextAccentCyan,
                        "Input_HeightVal",
                        "175",
                        "cm",
                        -66f,
                        cardGO.transform,
                        out heightInputField,
                        out heightPopupMinus5Btn,
                        out heightPopupMinus1Btn,
                        out heightPopupPlus1Btn,
                        out heightPopupPlus5Btn,
                        () => AdjustPopupHeight(-5f),
                        () => AdjustPopupHeight(-1f),
                        () => AdjustPopupHeight(1f),
                        () => AdjustPopupHeight(5f));
                    if (heightInputField != null) heightInputField.contentType = TMP_InputField.ContentType.DecimalNumber;

                    // Section 2: WEIGHT (kg)
                    CreatePopupBiometricSection(
                        "Weight_Section",
                        "BODY WEIGHT (kg)",
                        "icon_biometric_weight",
                        ModernUITheme.TextAccentGold,
                        "Input_WeightVal",
                        "70",
                        "kg",
                        -128f,
                        cardGO.transform,
                        out weightInputField,
                        out weightPopupMinus5Btn,
                        out weightPopupMinus1Btn,
                        out weightPopupPlus1Btn,
                        out weightPopupPlus5Btn,
                        () => AdjustPopupWeight(-5f),
                        () => AdjustPopupWeight(-1f),
                        () => AdjustPopupWeight(1f),
                        () => AdjustPopupWeight(5f));
                    if (weightInputField != null) weightInputField.contentType = TMP_InputField.ContentType.DecimalNumber;

                    // Section 3: AGE (years)
                    CreatePopupBiometricSection(
                        "Age_Section",
                        "ATHLETE AGE (years)",
                        "icon_biometric_age",
                        new Color(0.65f, 0.55f, 0.98f, 1f),
                        "Input_AgeVal",
                        "24",
                        "yrs",
                        -190f,
                        cardGO.transform,
                        out ageInputField,
                        out agePopupMinus5Btn,
                        out agePopupMinus1Btn,
                        out agePopupPlus1Btn,
                        out agePopupPlus5Btn,
                        () => AdjustPopupAge(-5),
                        () => AdjustPopupAge(-1),
                        () => AdjustPopupAge(1),
                        () => AdjustPopupAge(5));
                    if (ageInputField != null) ageInputField.contentType = TMP_InputField.ContentType.IntegerNumber;

                    // Section 4: BMI Summary Card
                    GameObject bmiCardGO = new GameObject("Card_BmiSummary", typeof(RectTransform), typeof(Image));
                    bmiCardGO.transform.SetParent(cardGO.transform, false);
                    RectTransform bcRect = bmiCardGO.GetComponent<RectTransform>();
                    bcRect.anchorMin = new Vector2(0f, 1f);
                    bcRect.anchorMax = new Vector2(1f, 1f);
                    bcRect.pivot = new Vector2(0.5f, 1f);
                    bcRect.anchoredPosition = new Vector2(0f, -254f);
                    bcRect.sizeDelta = new Vector2(-32f, 54f);

                    Image bcImg = bmiCardGO.GetComponent<Image>();
                    bcImg.color = ModernUITheme.ResolveCardBg;
                    ModernUITheme.ApplyCardOutline(bmiCardGO, ModernUITheme.ResolveBorder);

                    // BMI Icon Logo
                    GameObject bmiIconGO = new GameObject("Icon_Bmi", typeof(RectTransform), typeof(Image));
                    bmiIconGO.transform.SetParent(bmiCardGO.transform, false);
                    RectTransform biRect = bmiIconGO.GetComponent<RectTransform>();
                    biRect.anchorMin = biRect.anchorMax = biRect.pivot = new Vector2(0f, 0.5f);
                    biRect.anchoredPosition = new Vector2(20f, 0f);
                    biRect.sizeDelta = new Vector2(22f, 22f);
                    Image biImg = bmiIconGO.GetComponent<Image>();
                    biImg.sprite = LoadBiometricSprite("icon_biometric_bmi");
                    biImg.color = ModernUITheme.TextAccentMint;
                    biImg.raycastTarget = false;

                    GameObject bmiTxtGO = new GameObject("Text_Bmi", typeof(RectTransform), typeof(TextMeshProUGUI));
                    bmiTxtGO.transform.SetParent(bmiCardGO.transform, false);
                    RectTransform btRect = bmiTxtGO.GetComponent<RectTransform>();
                    btRect.anchorMin = Vector2.zero;
                    btRect.anchorMax = Vector2.one;
                    btRect.offsetMin = new Vector2(38f, 4f);
                    btRect.offsetMax = new Vector2(-10f, -4f);
                    TextMeshProUGUI btTmp = bmiTxtGO.GetComponent<TextMeshProUGUI>();
                    btTmp.fontSize = 11;
                    btTmp.alignment = TextAlignmentOptions.Center;
                    btTmp.text = "<b>BMI:</b> 22.9 kg/m² (Normal / Healthy)  •  <b>Age:</b> 24 yrs  •  <b>Height:</b> 175 cm";
                    biometricsBmiText = btTmp;

                    // Section 5: Action Buttons Row (Cancel, Save)
                    GameObject actionRow = new GameObject("Action_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                    actionRow.transform.SetParent(cardGO.transform, false);
                    RectTransform arRect = actionRow.GetComponent<RectTransform>();
                    arRect.anchorMin = new Vector2(0f, 0f);
                    arRect.anchorMax = new Vector2(1f, 0f);
                    arRect.pivot = new Vector2(0.5f, 0f);
                    arRect.anchoredPosition = new Vector2(0f, 16f);
                    arRect.sizeDelta = new Vector2(-32f, 40f);
                    HorizontalLayoutGroup ahlg = actionRow.GetComponent<HorizontalLayoutGroup>();
                    ahlg.childControlWidth = true; ahlg.childControlHeight = true;
                    ahlg.childForceExpandWidth = false; ahlg.childForceExpandHeight = true;
                    ahlg.spacing = 14;

                    GameObject cancelGO = CreateActionButton("Btn_Cancel", "CANCEL", actionRow.transform, ModernUITheme.BtnSlateDark, ModernUITheme.ResolveBorder, CloseHeightPopup);
                    LayoutElement cLE = cancelGO.GetComponent<LayoutElement>() ?? cancelGO.AddComponent<LayoutElement>();
                    cLE.preferredWidth = 130f;
                    cLE.preferredHeight = 40f;
                    cLE.flexibleWidth = 0f;
                    heightPopupCancelBtn = cancelGO.GetComponent<Button>();

                    GameObject saveGO = CreateActionButton("Btn_Save", "SAVE & APPLY BIOMETRICS", actionRow.transform, ModernUITheme.BtnPlay, ModernUITheme.TextAccentMint, SaveHeightFromPopup);
                    LayoutElement sLE = saveGO.GetComponent<LayoutElement>() ?? saveGO.AddComponent<LayoutElement>();
                    sLE.preferredWidth = 280f;
                    sLE.preferredHeight = 40f;
                    sLE.flexibleWidth = 1f;
                    heightPopupSaveBtn = saveGO.GetComponent<Button>();

                    heightInputPopup = overlayGO;
                    overlayGO.SetActive(false);
                }
            }

            if (heightPopupCloseBtn != null)
            {
                heightPopupCloseBtn.onClick.RemoveAllListeners();
                heightPopupCloseBtn.onClick.AddListener(CloseHeightPopup);
            }
            if (heightPopupCancelBtn != null)
            {
                heightPopupCancelBtn.onClick.RemoveAllListeners();
                heightPopupCancelBtn.onClick.AddListener(CloseHeightPopup);
            }
            if (heightPopupSaveBtn != null)
            {
                heightPopupSaveBtn.onClick.RemoveAllListeners();
                heightPopupSaveBtn.onClick.AddListener(SaveHeightFromPopup);
            }
            if (heightInputField != null)
            {
                heightInputField.onValueChanged.RemoveAllListeners();
                heightInputField.onValueChanged.AddListener((val) => UpdatePopupBMI());
                heightInputField.onSubmit.RemoveAllListeners();
                heightInputField.onSubmit.AddListener((val) => SaveHeightFromPopup());
            }
            if (weightInputField != null)
            {
                weightInputField.onValueChanged.RemoveAllListeners();
                weightInputField.onValueChanged.AddListener((val) => UpdatePopupBMI());
                weightInputField.onSubmit.RemoveAllListeners();
                weightInputField.onSubmit.AddListener((val) => SaveHeightFromPopup());
            }
            if (ageInputField != null)
            {
                ageInputField.onValueChanged.RemoveAllListeners();
                ageInputField.onValueChanged.AddListener((val) => UpdatePopupBMI());
                ageInputField.onSubmit.RemoveAllListeners();
                ageInputField.onSubmit.AddListener((val) => SaveHeightFromPopup());
            }
        }

        private void BindHeightPopupReferences(Transform popupT)
        {
            if (popupT == null) return;
            heightPopupTitleText = popupT.Find("Popup_Card/Header_Row/Text_Title")?.GetComponent<TextMeshProUGUI>();
            heightPopupCloseBtn = popupT.Find("Popup_Card/Header_Row/Btn_Close")?.GetComponent<Button>();

            // Height section
            heightInputField = popupT.Find("Popup_Card/Height_Section/Input_Row/Input_HeightVal")?.GetComponent<TMP_InputField>()
                               ?? popupT.Find("Popup_Card/Input_Row/Input_HeightVal")?.GetComponent<TMP_InputField>();
            heightPopupMinus5Btn = popupT.Find("Popup_Card/Height_Section/Input_Row/Stepper_Row/Btn_Minus5")?.GetComponent<Button>()
                                   ?? popupT.Find("Popup_Card/Stepper_Row/Btn_Minus5")?.GetComponent<Button>();
            heightPopupMinus1Btn = popupT.Find("Popup_Card/Height_Section/Input_Row/Stepper_Row/Btn_Minus1")?.GetComponent<Button>()
                                   ?? popupT.Find("Popup_Card/Stepper_Row/Btn_Minus1")?.GetComponent<Button>();
            heightPopupPlus1Btn = popupT.Find("Popup_Card/Height_Section/Input_Row/Stepper_Row/Btn_Plus1")?.GetComponent<Button>()
                                  ?? popupT.Find("Popup_Card/Stepper_Row/Btn_Plus1")?.GetComponent<Button>();
            heightPopupPlus5Btn = popupT.Find("Popup_Card/Height_Section/Input_Row/Stepper_Row/Btn_Plus5")?.GetComponent<Button>()
                                  ?? popupT.Find("Popup_Card/Stepper_Row/Btn_Plus5")?.GetComponent<Button>();

            // Weight section
            weightInputField = popupT.Find("Popup_Card/Weight_Section/Input_Row/Input_WeightVal")?.GetComponent<TMP_InputField>();
            weightPopupMinus5Btn = popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_Minus5")?.GetComponent<Button>()
                                   ?? popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_WeightMinus5")?.GetComponent<Button>();
            weightPopupMinus1Btn = popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_Minus1")?.GetComponent<Button>()
                                   ?? popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_WeightMinus1")?.GetComponent<Button>();
            weightPopupPlus1Btn = popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_Plus1")?.GetComponent<Button>()
                                  ?? popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_WeightPlus1")?.GetComponent<Button>();
            weightPopupPlus5Btn = popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_Plus5")?.GetComponent<Button>()
                                  ?? popupT.Find("Popup_Card/Weight_Section/Input_Row/Stepper_Row/Btn_WeightPlus5")?.GetComponent<Button>();

            // Age section
            ageInputField = popupT.Find("Popup_Card/Age_Section/Input_Row/Input_AgeVal")?.GetComponent<TMP_InputField>();
            agePopupMinus5Btn = popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_Minus5")?.GetComponent<Button>()
                                ?? popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_AgeMinus5")?.GetComponent<Button>();
            agePopupMinus1Btn = popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_Minus1")?.GetComponent<Button>()
                                ?? popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_AgeMinus1")?.GetComponent<Button>();
            agePopupPlus1Btn = popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_Plus1")?.GetComponent<Button>()
                               ?? popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_AgePlus1")?.GetComponent<Button>();
            agePopupPlus5Btn = popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_Plus5")?.GetComponent<Button>()
                               ?? popupT.Find("Popup_Card/Age_Section/Input_Row/Stepper_Row/Btn_AgePlus5")?.GetComponent<Button>();

            // BMI readout
            biometricsBmiText = popupT.Find("Popup_Card/Card_BmiSummary/Text_Bmi")?.GetComponent<TextMeshProUGUI>();

            // Actions
            heightPopupCancelBtn = popupT.Find("Popup_Card/Action_Row/Btn_Cancel")?.GetComponent<Button>();
            heightPopupSaveBtn = popupT.Find("Popup_Card/Action_Row/Btn_Save")?.GetComponent<Button>();
            RepairPopupLayout(popupT);
        }

        public static Sprite LoadIconSprite(string iconName)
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

        private static Sprite LoadBiometricSprite(string iconName)
        {
            return LoadIconSprite(iconName);
        }

        public static string CleanGlyphText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text
                .Replace("🎯", "")
                .Replace("👁", "")
                .Replace("📂", "")
                .Replace("↺", "")
                .Replace("⟲", "")
                .Replace("⟳", "")
                .Replace("🔓", "")
                .Replace("🔗", "")
                .Replace("🗎", "")
                .Replace("📊", "")
                .Replace("✕", "X")
                .Replace("☐", "")
                .Replace("\u25A1", "") // White square ☐
                .Replace("\u25A0", "") // Black square ■
                .Replace("\uFFFD", "") // Replacement character
                .Trim();
        }

        public static GameObject AttachOrUpdateButtonIcon(
            GameObject btnGO,
            string iconName,
            Color iconColor,
            string cleanText = null,
            Color? textColor = null,
            float iconSize = 14f,
            float spacing = 6f)
        {
            if (btnGO == null) return null;

            TextMeshProUGUI existingTmp = btnGO.GetComponentInChildren<TextMeshProUGUI>();
            if (cleanText == null && existingTmp != null)
            {
                cleanText = CleanGlyphText(existingTmp.text);
            }
            else if (cleanText != null)
            {
                cleanText = CleanGlyphText(cleanText);
            }

            Color effectiveTextColor = textColor ?? (existingTmp != null ? existingTmp.color : ModernUITheme.TextPrimary);

            // Case 1: Pure icon button (no text, e.g. rotate left/right, close)
            if (string.IsNullOrEmpty(cleanText))
            {
                Transform row = btnGO.transform.Find("Content_Row");
                if (row != null)
                {
                    if (Application.isPlaying) Destroy(row.gameObject);
                    else DestroyImmediate(row.gameObject);
                }

                Transform textChild = btnGO.transform.Find("Text");
                if (textChild != null)
                {
                    var tmpChild = textChild.GetComponent<TextMeshProUGUI>();
                    if (tmpChild != null) tmpChild.text = "";
                }

                Transform iconOnlyT = btnGO.transform.Find("Icon") ?? btnGO.transform.Find("Icon_Logo");
                GameObject iconOnlyGO;
                if (iconOnlyT != null)
                {
                    iconOnlyGO = iconOnlyT.gameObject;
                }
                else
                {
                    iconOnlyGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                    iconOnlyGO.transform.SetParent(btnGO.transform, false);
                }

                RectTransform ioRect = iconOnlyGO.GetComponent<RectTransform>();
                ioRect.anchorMin = ioRect.anchorMax = ioRect.pivot = new Vector2(0.5f, 0.5f);
                ioRect.anchoredPosition = Vector2.zero;
                ioRect.sizeDelta = new Vector2(iconSize, iconSize);

                Image ioImg = iconOnlyGO.GetComponent<Image>();
                ioImg.sprite = LoadIconSprite(iconName);
                ioImg.color = iconColor;
                ioImg.raycastTarget = false;

                return btnGO;
            }

            // Case 2: Icon + Text button
            Transform strayIcon = btnGO.transform.Find("Icon");
            if (strayIcon != null && strayIcon.parent == btnGO.transform)
            {
                if (Application.isPlaying) Destroy(strayIcon.gameObject);
                else DestroyImmediate(strayIcon.gameObject);
            }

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
            rowRect.offsetMin = Vector2.zero;
            rowRect.offsetMax = Vector2.zero;

            HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = spacing;

            // 1. Icon child
            Transform iconT = rowGO.transform.Find("Icon") ?? rowGO.transform.Find("Icon_Logo");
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

            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = LoadIconSprite(iconName);
            iconImg.color = iconColor;
            iconImg.raycastTarget = false;

            // 2. Text child
            Transform textT = rowGO.transform.Find("Text") ?? btnGO.transform.Find("Text");
            GameObject textGO;
            if (textT != null)
            {
                textGO = textT.gameObject;
                textGO.transform.SetParent(rowGO.transform, false);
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
            tmp.text = cleanText;
            tmp.color = effectiveTextColor;
            tmp.fontSize = (existingTmp != null && existingTmp.fontSize > 0) ? existingTmp.fontSize : 11;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;

            Vector2 pref = tmp.GetPreferredValues(cleanText);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.sizeDelta = new Vector2(pref.x + 4f, iconSize + 6f);

            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);

            return btnGO;
        }

        private void HealCameraToolbarButtons(Transform barT, SplitScreenOrbitCamera orbitCam, bool isLeft, Color accentCol)
        {
            if (barT == null) return;
            Transform frameT = barT.Find("Btn_Frame");
            if (frameT != null)
            {
                AttachOrUpdateButtonIcon(frameT.gameObject, "icon_frame", ModernUITheme.TextPrimary, "FRAME", ModernUITheme.TextPrimary, 13f, 4f);
                LayoutElement le = frameT.GetComponent<LayoutElement>();
                if (le != null) le.preferredWidth = 66f;
            }
            Transform rotLeftT = barT.Find("Btn_RotLeft");
            if (rotLeftT != null)
            {
                AttachOrUpdateButtonIcon(rotLeftT.gameObject, "icon_rot_left", ModernUITheme.TextPrimary, "", ModernUITheme.TextPrimary, 14f, 0f);
                LayoutElement le = rotLeftT.GetComponent<LayoutElement>();
                if (le != null) le.preferredWidth = 26f;
            }
            Transform rotRightT = barT.Find("Btn_RotRight");
            if (rotRightT != null)
            {
                AttachOrUpdateButtonIcon(rotRightT.gameObject, "icon_rot_right", ModernUITheme.TextPrimary, "", ModernUITheme.TextPrimary, 14f, 0f);
                LayoutElement le = rotRightT.GetComponent<LayoutElement>();
                if (le != null) le.preferredWidth = 26f;
            }
        }

        public void RepairSplitScreenButtonIcons()
        {
            Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            // 1. Top Navbar Buttons
            Transform rightControls = canvas.transform.Find("Top_Navbar/Right_Controls");
            if (rightControls != null)
            {
                Transform tglT = rightControls.Find("Btn_ToggleUI");
                if (tglT != null)
                {
                    string icon = isUIHidden ? "icon_eye_closed" : "icon_eye";
                    string label = isUIHidden ? "SHOW UI  [H]" : "HIDE UI  [H]";
                    AttachOrUpdateButtonIcon(tglT.gameObject, icon, ModernUITheme.TextPrimary, label, ModernUITheme.TextPrimary, 14f, 6f);
                }

                Transform syncT = rightControls.Find("Btn_SyncCameras");
                if (syncT != null)
                {
                    string icon = isCamerasSynced ? "icon_sync" : "icon_unsync";
                    string label = isCamerasSynced ? "SYNC CAMERAS: ON" : "SYNC CAMERAS: OFF";
                    Color col = isCamerasSynced ? ModernUITheme.TextAccentMint : ModernUITheme.TextSecondary;
                    AttachOrUpdateButtonIcon(syncT.gameObject, icon, col, label, col, 14f, 6f);
                }

                Transform resetViewsT = rightControls.Find("Btn_ResetCameras");
                if (resetViewsT != null)
                {
                    AttachOrUpdateButtonIcon(resetViewsT.gameObject, "icon_reset", ModernUITheme.TextPrimary, "RESET VIEWS", ModernUITheme.TextPrimary, 14f, 6f);
                }

                Transform resetSessT = rightControls.Find("Btn_ResetSession");
                if (resetSessT != null)
                {
                    AttachOrUpdateButtonIcon(resetSessT.gameObject, "icon_reset", ModernUITheme.TextPrimary, "RESET SESSION", ModernUITheme.TextPrimary, 14f, 6f);
                }
            }

            // 2. Trainee Screen HUD: Btn_LoadTraineeMotion & Prompt Text
            Transform traineeCard = canvas.transform.Find("Trainee_Screen_HUD/Trainee_InfoCard");
            if (traineeCard != null)
            {
                Transform loadT = traineeCard.Find("Btn_LoadTraineeMotion");
                if (loadT != null)
                {
                    AttachOrUpdateButtonIcon(loadT.gameObject, "icon_folder", ModernUITheme.TextAccentCyan, "LOAD TRAINEE MOTION", Color.white, 14f, 6f);
                }
            }
            Transform traineePrompt = canvas.transform.Find("Trainee_Screen_HUD/Prompt_Card_Trainee")
                ?? canvas.transform.Find("Trainee_Screen_HUD/Placeholder_Prompt_Trainee");
            if (traineePrompt != null)
            {
                TextMeshProUGUI pTxt = traineePrompt.GetComponentInChildren<TextMeshProUGUI>();
                if (pTxt != null)
                {
                    pTxt.text = CleanGlyphText(pTxt.text);
                }
            }

            // 3. Coach Screen HUD: Btn_LoadCoachMotion & Prompt Text
            Transform coachCard = canvas.transform.Find("Coach_Screen_HUD/Coach_InfoCard");
            if (coachCard != null)
            {
                Transform loadT = coachCard.Find("Btn_LoadCoachMotion");
                if (loadT != null)
                {
                    AttachOrUpdateButtonIcon(loadT.gameObject, "icon_folder", Color.white, "LOAD COACH MOTION", Color.white, 14f, 6f);
                }
            }
            Transform coachPrompt = canvas.transform.Find("Coach_Screen_HUD/Prompt_Card_Coach")
                ?? canvas.transform.Find("Coach_Screen_HUD/Placeholder_Prompt_Coach");
            if (coachPrompt != null)
            {
                TextMeshProUGUI pTxt = coachPrompt.GetComponentInChildren<TextMeshProUGUI>();
                if (pTxt != null)
                {
                    pTxt.text = CleanGlyphText(pTxt.text);
                }
            }

            // 4. Viewport Orbit Cam Floating Toolbars
            Transform traineeHUD = canvas.transform.Find("Trainee_Screen_HUD");
            if (traineeHUD != null)
            {
                Transform tb = traineeHUD.Find("Toolbar_TraineeCamera");
                if (tb != null) HealCameraToolbarButtons(tb, traineeOrbitCam, true, ModernUITheme.TextAccentCyan);
            }
            Transform coachHUD = canvas.transform.Find("Coach_Screen_HUD");
            if (coachHUD != null)
            {
                Transform tb = coachHUD.Find("Toolbar_CoachCamera");
                if (tb != null) HealCameraToolbarButtons(tb, coachOrbitCam, false, ModernUITheme.TextAccentGold);
            }

            // 5. Floating Show UI Button
            Transform floatShowT = canvas.transform.Find("Btn_FloatingShowUI");
            if (floatShowT != null)
            {
                AttachOrUpdateButtonIcon(floatShowT.gameObject, "icon_eye", ModernUITheme.TextAccentCyan, "UNHIDE UI  [H]", ModernUITheme.TextAccentCyan, 14f, 6f);
            }

            // 6. Biometrics Pop-up Modal (Clean Close Button & Sections)
            Transform popupT = canvas.transform.Find("Height_Input_Popup");
            if (popupT != null)
            {
                RepairPopupLayout(popupT);
                Transform closeT = popupT.Find("Popup_Card/Header_Row/Btn_Close");
                if (closeT != null)
                {
                    AttachOrUpdateButtonIcon(closeT.gameObject, "icon_close", ModernUITheme.TextSecondary, "", ModernUITheme.TextSecondary, 12f, 0f);
                }
            }
        }

        private GameObject CreatePopupBiometricSection(
            string sectionName,
            string labelText,
            string iconName,
            Color iconColor,
            string inputName,
            string defaultVal,
            string unitText,
            float topY,
            Transform parent,
            out TMP_InputField inputField,
            out Button minus5Btn,
            out Button minus1Btn,
            out Button plus1Btn,
            out Button plus5Btn,
            UnityEngine.Events.UnityAction minus5Action,
            UnityEngine.Events.UnityAction minus1Action,
            UnityEngine.Events.UnityAction plus1Action,
            UnityEngine.Events.UnityAction plus5Action)
        {
            GameObject secGO = new GameObject(sectionName, typeof(RectTransform));
            secGO.transform.SetParent(parent, false);
            RectTransform sRect = secGO.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(1f, 1f);
            sRect.pivot = new Vector2(0.5f, 1f);
            sRect.anchoredPosition = new Vector2(0f, topY);
            sRect.sizeDelta = new Vector2(-28f, 58f);

            // Label Row (Icon Logo + Text)
            GameObject lblRowGO = new GameObject("Label_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            lblRowGO.transform.SetParent(secGO.transform, false);
            RectTransform lrRect = lblRowGO.GetComponent<RectTransform>();
            lrRect.anchorMin = new Vector2(0f, 1f);
            lrRect.anchorMax = new Vector2(1f, 1f);
            lrRect.pivot = new Vector2(0f, 1f);
            lrRect.anchoredPosition = new Vector2(0f, 0f);
            lrRect.sizeDelta = new Vector2(0f, 18f);

            HorizontalLayoutGroup lhlg = lblRowGO.GetComponent<HorizontalLayoutGroup>();
            lhlg.childControlWidth = false;
            lhlg.childControlHeight = false;
            lhlg.childForceExpandWidth = false;
            lhlg.childForceExpandHeight = false;
            lhlg.spacing = 7;
            lhlg.childAlignment = TextAnchor.MiddleLeft;

            // Icon Logo
            GameObject iconGO = new GameObject("Icon_Logo", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(lblRowGO.transform, false);
            RectTransform iRect = iconGO.GetComponent<RectTransform>();
            iRect.sizeDelta = new Vector2(16f, 16f);
            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = LoadBiometricSprite(iconName);
            iconImg.color = iconColor;
            iconImg.raycastTarget = false;

            // Text Label
            GameObject lblGO = new GameObject("Text_Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGO.transform.SetParent(lblRowGO.transform, false);
            RectTransform lRect = lblGO.GetComponent<RectTransform>();
            lRect.sizeDelta = new Vector2(300f, 18f);
            TextMeshProUGUI lTmp = lblGO.GetComponent<TextMeshProUGUI>();
            lTmp.text = labelText;
            lTmp.fontSize = 11;
            lTmp.fontStyle = FontStyles.Bold;
            lTmp.color = ModernUITheme.TextSecondary;
            lTmp.alignment = TextAlignmentOptions.MidlineLeft;
            lTmp.enableWordWrapping = false;
            lTmp.raycastTarget = false;

            // Row for Input + Unit + Steppers
            GameObject rowGO = new GameObject("Input_Row", typeof(RectTransform));
            rowGO.transform.SetParent(secGO.transform, false);
            RectTransform rRect = rowGO.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0f, 0f);
            rRect.anchorMax = new Vector2(1f, 0f);
            rRect.pivot = new Vector2(0.5f, 0f);
            rRect.anchoredPosition = new Vector2(0f, 2f);
            rRect.sizeDelta = new Vector2(0f, 32f);

            // Input Field
            inputField = CreatePopupInputField(inputName, defaultVal, rowGO.transform, new Vector2(85f, 30f));
            RectTransform ifRect = inputField.GetComponent<RectTransform>();
            ifRect.anchorMin = ifRect.anchorMax = ifRect.pivot = new Vector2(0f, 0.5f);
            ifRect.anchoredPosition = new Vector2(42.5f, 0f);

            // Unit Label
            GameObject unitGO = new GameObject("Text_Unit", typeof(RectTransform), typeof(TextMeshProUGUI));
            unitGO.transform.SetParent(rowGO.transform, false);
            RectTransform uRect = unitGO.GetComponent<RectTransform>();
            uRect.anchorMin = uRect.anchorMax = uRect.pivot = new Vector2(0f, 0.5f);
            uRect.anchoredPosition = new Vector2(105f, 0f);
            uRect.sizeDelta = new Vector2(34f, 30f);
            TextMeshProUGUI uTmp = unitGO.GetComponent<TextMeshProUGUI>();
            uTmp.text = unitText;
            uTmp.fontSize = 13;
            uTmp.fontStyle = FontStyles.Bold;
            uTmp.color = ModernUITheme.TextAccentCyan;
            uTmp.alignment = TextAlignmentOptions.MidlineLeft;

            // Steppers Row
            GameObject stepRow = new GameObject("Stepper_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            stepRow.transform.SetParent(rowGO.transform, false);
            RectTransform srRect = stepRow.GetComponent<RectTransform>();
            srRect.anchorMin = srRect.anchorMax = srRect.pivot = new Vector2(1f, 0.5f);
            srRect.anchoredPosition = new Vector2(0f, 0f);
            srRect.sizeDelta = new Vector2(230f, 26f);

            HorizontalLayoutGroup shlg = stepRow.GetComponent<HorizontalLayoutGroup>();
            shlg.childControlWidth = true; shlg.childControlHeight = true;
            shlg.childForceExpandWidth = true; shlg.childForceExpandHeight = true;
            shlg.spacing = 6;

            minus5Btn = CreateStepperButton("Btn_Minus5", "-5", stepRow.transform, minus5Action);
            minus1Btn = CreateStepperButton("Btn_Minus1", "-1", stepRow.transform, minus1Action);
            plus1Btn = CreateStepperButton("Btn_Plus1", "+1", stepRow.transform, plus1Action);
            plus5Btn = CreateStepperButton("Btn_Plus5", "+5", stepRow.transform, plus5Action);

            return secGO;
        }

        private TMP_InputField CreatePopupInputField(string name, string placeholder, Transform parent, Vector2 size)
        {
            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGO.transform.SetParent(parent, false);
            RectTransform rect = inputGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = inputGO.GetComponent<Image>();
            img.color = ModernUITheme.InputBg;
            ModernUITheme.ApplyCardOutline(inputGO, ModernUITheme.InputBorder);

            TMP_InputField tmpInput = inputGO.GetComponent<TMP_InputField>();

            // Text
            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(inputGO.transform, false);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(8, 0); tr.offsetMax = new Vector2(-8, 0);
            TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.text = "";
            tmp.fontSize = 15;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmpInput.textComponent = tmp;

            // Placeholder
            GameObject phGO = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
            phGO.transform.SetParent(inputGO.transform, false);
            RectTransform phr = phGO.GetComponent<RectTransform>();
            phr.anchorMin = Vector2.zero; phr.anchorMax = Vector2.one;
            phr.offsetMin = new Vector2(8, 0); phr.offsetMax = new Vector2(-8, 0);
            TextMeshProUGUI phTmp = phGO.GetComponent<TextMeshProUGUI>();
            phTmp.text = placeholder;
            phTmp.fontSize = 15;
            phTmp.color = ModernUITheme.TextMuted;
            phTmp.alignment = TextAlignmentOptions.Center;
            tmpInput.placeholder = phTmp;

            return tmpInput;
        }

        private Button CreateStepperButton(string name, string label, Transform parent, UnityEngine.Events.UnityAction action)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            Image img = btnGO.GetComponent<Image>();
            img.color = ModernUITheme.ResolveCardBg;
            img.raycastTarget = true;
            ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.ResolveBorder);

            Button btn = btnGO.GetComponent<Button>();
            btn.targetGraphic = img;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            if (action != null) btn.onClick.AddListener(action);

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(btnGO.transform, false);
            RectTransform tr = txtGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 11;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;

            return btn;
        }

        private GameObject CreateActionButton(string name, string label, Transform parent, Color bgColor, Color outlineColor, UnityEngine.Events.UnityAction action)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;
            ModernUITheme.ApplyButtonOutline(btnGO, outlineColor);

            Button btn = btnGO.GetComponent<Button>();
            btn.targetGraphic = img;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            if (action != null) btn.onClick.AddListener(action);

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(btnGO.transform, false);
            RectTransform tr = txtGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 12;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;

            return btnGO;
        }

        public void RepairPopupLayout(Transform popupT)
        {
            if (popupT == null) return;

            Transform cardT = popupT.Find("Popup_Card");
            if (cardT == null) return;

            RectTransform cRect = cardT.GetComponent<RectTransform>();
            if (cRect != null)
            {
                cRect.sizeDelta = new Vector2(480f, 440f);
            }

            // 1. Clean Close Button glyph (replace '✕' / missing square with icon_close)
            Transform closeBtnT = cardT.Find("Header_Row/Btn_Close");
            if (closeBtnT != null)
            {
                AttachOrUpdateButtonIcon(closeBtnT.gameObject, "icon_close", ModernUITheme.TextSecondary, "", ModernUITheme.TextSecondary, 12f, 0f);
            }

            // 2. Attach proper graphical Icon Logos and clean text for each input section
            RepairBiometricSection(cardT.Find("Height_Section"), "BODY HEIGHT (cm)", "icon_biometric_height", ModernUITheme.TextAccentCyan);
            RepairBiometricSection(cardT.Find("Weight_Section"), "BODY WEIGHT (kg)", "icon_biometric_weight", ModernUITheme.TextAccentGold);
            RepairBiometricSection(cardT.Find("Age_Section"), "ATHLETE AGE (years)", "icon_biometric_age", new Color(0.65f, 0.55f, 0.98f, 1f));

            // 3. BMI Summary Card Icon & Clean Text
            Transform bmiCardT = cardT.Find("Card_BmiSummary");
            if (bmiCardT != null)
            {
                Transform existingBmiIcon = bmiCardT.Find("Icon_Bmi");
                if (existingBmiIcon == null)
                {
                    GameObject bmiIconGO = new GameObject("Icon_Bmi", typeof(RectTransform), typeof(Image));
                    bmiIconGO.transform.SetParent(bmiCardT, false);
                    RectTransform biRect = bmiIconGO.GetComponent<RectTransform>();
                    biRect.anchorMin = biRect.anchorMax = biRect.pivot = new Vector2(0f, 0.5f);
                    biRect.anchoredPosition = new Vector2(20f, 0f);
                    biRect.sizeDelta = new Vector2(22f, 22f);
                    Image biImg = bmiIconGO.GetComponent<Image>();
                    biImg.sprite = LoadBiometricSprite("icon_biometric_bmi");
                    biImg.color = ModernUITheme.TextAccentMint;
                    biImg.raycastTarget = false;
                }

                TextMeshProUGUI btTmp = bmiCardT.GetComponentInChildren<TextMeshProUGUI>();
                if (btTmp != null)
                {
                    if (btTmp.text.Contains("📊") || btTmp.text.Contains("☐"))
                    {
                        btTmp.text = btTmp.text.Replace("📊", "").Replace("☐", "").TrimStart();
                    }
                    RectTransform btRect = btTmp.GetComponent<RectTransform>();
                    if (btRect != null)
                    {
                        btRect.offsetMin = new Vector2(38f, 4f);
                        btRect.offsetMax = new Vector2(-10f, -4f);
                    }
                }
            }

            // 4. Action Row (Cancel, Save)
            Transform actionRowT = cardT.Find("Action_Row");
            if (actionRowT != null)
            {
                RectTransform arRect = actionRowT.GetComponent<RectTransform>();
                if (arRect != null)
                {
                    arRect.anchorMin = new Vector2(0f, 0f);
                    arRect.anchorMax = new Vector2(1f, 0f);
                    arRect.pivot = new Vector2(0.5f, 0f);
                    arRect.anchoredPosition = new Vector2(0f, 16f);
                    arRect.sizeDelta = new Vector2(-32f, 40f);
                }

                HorizontalLayoutGroup ahlg = actionRowT.GetComponent<HorizontalLayoutGroup>();
                if (ahlg != null)
                {
                    ahlg.childControlWidth = true;
                    ahlg.childControlHeight = true;
                    ahlg.childForceExpandWidth = false;
                    ahlg.childForceExpandHeight = true;
                    ahlg.spacing = 14;
                }

                Transform cancelT = actionRowT.Find("Btn_Cancel");
                if (cancelT != null)
                {
                    LayoutElement le = cancelT.GetComponent<LayoutElement>() ?? cancelT.gameObject.AddComponent<LayoutElement>();
                    le.preferredWidth = 130f;
                    le.preferredHeight = 40f;
                    le.flexibleWidth = 0f;
                    TextMeshProUGUI tmp = cancelT.GetComponentInChildren<TextMeshProUGUI>();
                    if (tmp != null)
                    {
                        tmp.enableWordWrapping = false;
                        tmp.overflowMode = TextOverflowModes.Ellipsis;
                        tmp.fontSize = 12;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.raycastTarget = false;
                    }
                }

                Transform saveT = actionRowT.Find("Btn_Save");
                if (saveT != null)
                {
                    LayoutElement le = saveT.GetComponent<LayoutElement>() ?? saveT.gameObject.AddComponent<LayoutElement>();
                    le.preferredWidth = 280f;
                    le.preferredHeight = 40f;
                    le.flexibleWidth = 1f;
                    TextMeshProUGUI tmp = saveT.GetComponentInChildren<TextMeshProUGUI>();
                    if (tmp != null)
                    {
                        tmp.enableWordWrapping = false;
                        tmp.overflowMode = TextOverflowModes.Ellipsis;
                        tmp.fontSize = 12;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.raycastTarget = false;
                        tmp.text = "SAVE & APPLY BIOMETRICS";
                    }
                }

                if (arRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(arRect);
            }

            // Ensure steppers don't wrap either
            foreach (var btn in popupT.GetComponentsInChildren<Button>(true))
            {
                var txt = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null)
                {
                    txt.enableWordWrapping = false;
                    txt.raycastTarget = false;
                }
            }

            if (cRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(cRect);
        }

        private static void RepairBiometricSection(Transform secT, string cleanLabel, string iconName, Color iconColor)
        {
            if (secT == null) return;

            Transform labelRowT = secT.Find("Label_Row");
            Transform iconT = labelRowT != null ? labelRowT.Find("Icon_Logo") : secT.Find("Icon_Logo");

            if (labelRowT == null && iconT == null)
            {
                Transform labelT = secT.Find("Text_Label");
                if (labelT != null)
                {
                    GameObject rowGO = new GameObject("Label_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                    rowGO.transform.SetParent(secT, false);
                    rowGO.transform.SetSiblingIndex(0);
                    RectTransform rRect = rowGO.GetComponent<RectTransform>();
                    rRect.anchorMin = new Vector2(0f, 1f);
                    rRect.anchorMax = new Vector2(1f, 1f);
                    rRect.pivot = new Vector2(0f, 1f);
                    rRect.anchoredPosition = new Vector2(0f, 0f);
                    rRect.sizeDelta = new Vector2(0f, 18f);

                    HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
                    hlg.childControlWidth = false;
                    hlg.childControlHeight = false;
                    hlg.childForceExpandWidth = false;
                    hlg.childForceExpandHeight = false;
                    hlg.spacing = 7;
                    hlg.childAlignment = TextAnchor.MiddleLeft;

                    GameObject iconGO = new GameObject("Icon_Logo", typeof(RectTransform), typeof(Image));
                    iconGO.transform.SetParent(rowGO.transform, false);
                    RectTransform iRect = iconGO.GetComponent<RectTransform>();
                    iRect.sizeDelta = new Vector2(16f, 16f);
                    Image img = iconGO.GetComponent<Image>();
                    img.sprite = LoadBiometricSprite(iconName);
                    img.color = iconColor;
                    img.raycastTarget = false;

                    labelT.SetParent(rowGO.transform, false);
                    RectTransform ltRect = labelT.GetComponent<RectTransform>();
                    ltRect.sizeDelta = new Vector2(300f, 18f);

                    TextMeshProUGUI tmp = labelT.GetComponent<TextMeshProUGUI>();
                    if (tmp != null)
                    {
                        tmp.text = cleanLabel;
                        tmp.enableWordWrapping = false;
                        tmp.alignment = TextAlignmentOptions.MidlineLeft;
                    }
                }
            }
            else
            {
                TextMeshProUGUI tmp = secT.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.text = cleanLabel;
                    tmp.enableWordWrapping = false;
                }
                if (iconT != null)
                {
                    Image img = iconT.GetComponent<Image>();
                    if (img != null)
                    {
                        if (img.sprite == null) img.sprite = LoadBiometricSprite(iconName);
                        img.color = iconColor;
                    }
                }
            }
        }

        #endregion
    }
}
