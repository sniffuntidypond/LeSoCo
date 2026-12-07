using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.VideoEditor;
using LeSoCo.SplitScreen;

namespace LeSoCo.UI
{
    [System.Serializable]
    public class TutorialStep
    {
        public string stepID;
        public string targetObjectName;
        public string title;
        [TextArea(2, 6)]
        public string description;
        public Sprite iconSprite;
        public string iconPath;
        public bool isCenterCard = false;
        public Vector2 customOffset = Vector2.zero;
        public string actionButtonText = "";

        public TutorialStep(string id, string targetName, string title, string description, string iconPath = "", bool center = false, string actionBtnText = "")
        {
            this.stepID = id;
            this.targetObjectName = targetName;
            this.title = title;
            this.description = description;
            this.iconPath = iconPath;
            this.isCenterCard = center;
            this.actionButtonText = actionBtnText;
        }
    }

    /// <summary>
    /// Interactive Onboarding & Feature Walkthrough Tutorial System.
    /// Dimmed greyed-out backdrop overlay, glowing spotlight bounding frame on target features,
    /// floating step cards with progress indication, and immediate 'Skip Tutorial' availability at every step.
    /// </summary>
    public class OnboardingTutorialController : MonoBehaviour
    {
        public static OnboardingTutorialController Instance { get; private set; }

        public const string PREF_KEY_COMPLETED = "LeSoCo_TutorialCompleted";
        public const string PREF_KEY_SHOW_ON_STARTUP = "LeSoCo_TutorialShowOnStartup";
        public const string PREF_KEY_RESUME_STEP = "LeSoCo_TutorialResumeStep";

        [Header("State")]
        public bool isTutorialActive = false;
        public int currentStepIndex = 0;
        public bool showOnStartup = true;
        public KeyCode shortcutKey = KeyCode.F1;

        [Header("Card Action Button")]
        public GameObject cardActionRow;
        public Button cardActionButton;
        public TextMeshProUGUI cardActionButtonText;

        [Header("UI References")]
        public Canvas targetCanvas;
        public GameObject overlayRoot;
        public CanvasGroup overlayCanvasGroup;
        public Image backdropImage;
        public RectTransform spotlightFrame;
        public Image spotlightImage;
        public Outline spotlightOutline;
        public RectTransform cardRect;
        public Image cardBackgroundImage;
        public Image iconImage;
        public TextMeshProUGUI badgeText;
        public TextMeshProUGUI titleText;
        public TextMeshProUGUI descriptionText;
        public TextMeshProUGUI progressText;
        public RectTransform progressBarBg;
        public RectTransform progressBarFill;
        public Button nextButton;
        public TextMeshProUGUI nextButtonText;
        public Button prevButton;
        public Button skipButton;
        public Button closeButton;

        [Header("Spotlight Cutout & Outline Frame")]
        public Image fullScrim;
        public RectTransform scrimTop;
        public RectTransform scrimBottom;
        public RectTransform scrimLeft;
        public RectTransform scrimRight;
        public Image spotlightBadgeDot;
        public TextMeshProUGUI spotlightBadgeText;
        public List<Image> outlineBorderImages = new List<Image>();
        public List<Image> outlineCornerImages = new List<Image>();
        public List<Image> outlineHaloImages = new List<Image>();

        [Header("Tutorial Sequence")]
        public List<TutorialStep> steps = new List<TutorialStep>();

        private CoachOrbitCamera cachedCameraScript;
        private Coroutine transitionCoroutine;
        private bool wasReturningFromEditor = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            wasReturningFromEditor = VideoEditorController.IsReturningFromEditor ||
                                     PlayerPrefs.GetInt(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR, 0) == 1 ||
                                     CoachTraineeSplitScreenController.IsReturningFromSplitScreen ||
                                     PlayerPrefs.GetInt(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN, 0) == 1;

            bool isAppleStudio = StudioNavigationController.Instance != null ||
                                 FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null;

            if (isAppleStudio || steps == null || steps.Count < 11 || !HasStep("HideAll") || !HasStep("ShowAll") || !HasStep("VideoEditor"))
            {
                PopulateDefaultSteps();
            }

            // Always check preference (default to true: 1)
            if (PlayerPrefs.HasKey(PREF_KEY_SHOW_ON_STARTUP))
            {
                showOnStartup = PlayerPrefs.GetInt(PREF_KEY_SHOW_ON_STARTUP, 1) == 1;
            }
            else
            {
                showOnStartup = true;
            }

            EnsureUIExists();

            // When transitioning/returning from Video Editor to the coach session, ensure tutorial never shows up
            if (wasReturningFromEditor)
            {
                if (PlayerPrefs.HasKey(PREF_KEY_RESUME_STEP))
                {
                    PlayerPrefs.DeleteKey(PREF_KEY_RESUME_STEP);
                    PlayerPrefs.Save();
                }
                DismissTutorialImmediate();
                return;
            }

            // Check if returning from Video Editor to resume tutorial
            if (PlayerPrefs.HasKey(PREF_KEY_RESUME_STEP))
            {
                int resumeIndex = PlayerPrefs.GetInt(PREF_KEY_RESUME_STEP, 0);
                PlayerPrefs.DeleteKey(PREF_KEY_RESUME_STEP);
                PlayerPrefs.Save();

                currentStepIndex = Mathf.Clamp(resumeIndex + 1, 0, steps.Count - 1);
                LaunchTutorial(restartFromBeginning: false, immediate: true);
            }
            // Make the tutorial the very first thing visible on screen immediately
            // only if not already completed by the user
            bool alreadyCompleted = PlayerPrefs.GetInt(PREF_KEY_COMPLETED, 0) == 1;
            if (showOnStartup && !alreadyCompleted)
            {
                LaunchTutorial(true, immediate: true);
            }
        }

        private void Start()
        {
            cachedCameraScript = FindFirstObjectByType<CoachOrbitCamera>();

            bool isReturning = wasReturningFromEditor ||
                               VideoEditorController.IsReturningFromEditor ||
                               PlayerPrefs.GetInt(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR, 0) == 1 ||
                               CoachTraineeSplitScreenController.IsReturningFromSplitScreen ||
                               PlayerPrefs.GetInt(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN, 0) == 1;

            // Silence tutorial on transition from video editor
            if (isReturning)
            {
                if (PlayerPrefs.HasKey(PREF_KEY_RESUME_STEP))
                {
                    PlayerPrefs.DeleteKey(PREF_KEY_RESUME_STEP);
                    PlayerPrefs.Save();
                }
                DismissTutorialImmediate();
                return;
            }

            // Resume check on start
            if (PlayerPrefs.HasKey(PREF_KEY_RESUME_STEP))
            {
                int resumeIndex = PlayerPrefs.GetInt(PREF_KEY_RESUME_STEP, 0);
                PlayerPrefs.DeleteKey(PREF_KEY_RESUME_STEP);
                PlayerPrefs.Save();

                currentStepIndex = Mathf.Clamp(resumeIndex + 1, 0, steps.Count - 1);
                LaunchTutorial(restartFromBeginning: false, immediate: true);
            }
            // Ensure tutorial is displayed first thing when starting (if not already completed)
            else if (showOnStartup && PlayerPrefs.GetInt(PREF_KEY_COMPLETED, 0) == 0 && !isTutorialActive)
            {
                LaunchTutorial(true, immediate: true);
            }
        }

        private void Update()
        {
            // Global toggle shortcut
            if (Input.GetKeyDown(shortcutKey))
            {
                if (isTutorialActive)
                {
                    SkipTutorial();
                }
                else
                {
                    LaunchTutorial(true);
                }
                return;
            }

            if (!isTutorialActive) return;

            // Escape key skips the tutorial anytime
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                SkipTutorial();
                return;
            }

            // Keyboard navigation
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.Return))
            {
                OnNextClicked();
            }
            else if (Input.GetKeyDown(KeyCode.LeftArrow))
            {
                OnPrevClicked();
            }

            // Dynamic glowing outline animation and scrim alignment
            if (isTutorialActive && spotlightFrame != null && spotlightFrame.gameObject.activeInHierarchy)
            {
                UpdateScrimQuads(spotlightFrame.anchoredPosition, spotlightFrame.sizeDelta);

                float pulse = Mathf.PingPong(Time.unscaledTime * 2.4f, 0.4f) + 0.6f;
                Color borderCol = new Color(0f, 0.85f, 1f, pulse);
                Color cornerCol = new Color(0.7f, 0.95f, 1f, pulse);
                Color haloCol = new Color(0f, 0.7f, 1f, pulse * 0.35f);

                for (int i = 0; i < outlineBorderImages.Count; i++)
                {
                    if (outlineBorderImages[i] != null) outlineBorderImages[i].color = borderCol;
                }
                for (int i = 0; i < outlineCornerImages.Count; i++)
                {
                    if (outlineCornerImages[i] != null) outlineCornerImages[i].color = cornerCol;
                }
                for (int i = 0; i < outlineHaloImages.Count; i++)
                {
                    if (outlineHaloImages[i] != null) outlineHaloImages[i].color = haloCol;
                }
                if (spotlightBadgeDot != null)
                {
                    spotlightBadgeDot.color = cornerCol;
                }
            }
        }

        public bool HasStep(string stepID)
        {
            if (steps == null) return false;
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i] != null && steps[i].stepID == stepID) return true;
            }
            return false;
        }

        /// <summary>
        /// Populates default onboarding steps for LeSoCo.
        /// </summary>
        public void PopulateDefaultSteps()
        {
            steps.Clear();

            bool isAppleStudio = StudioNavigationController.Instance != null ||
                                 FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null;

            if (isAppleStudio)
            {
                steps.Add(new TutorialStep(
                    "Welcome",
                    "",
                    "Welcome to LeSoCo Studio",
                    "Your streamlined 3D motion coaching and biomechanical analysis workspace. Take a quick tour of the controls, or press Esc / Skip anytime to dive right in.",
                    "Assets/UI Images/motion_analysis_icon.jpg",
                    center: true
                ));

                steps.Add(new TutorialStep(
                    "OrbitCamera",
                    "",
                    "Unobstructed 3D Athlete Stage",
                    "Inspect posture and movement from any angle across the open 3D stage:\n• Left-Click Drag: 360° orbit around athlete\n• Right-Click Drag: Pan across the floor\n• Scroll Wheel: Smooth zoom\n• Double-Click: Focus on a specific joint",
                    "Assets/UI Images/icon_playback_1785596784886.jpg",
                    center: true
                ));

                steps.Add(new TutorialStep(
                    "TopBar",
                    "Top_Studio_Bar",
                    "Top Studio Navigation Bar",
                    "Monitor your active clip and Coach/Trainee status on the left, switch side-sheet tools in the center (Capture, Annotate, Metrics, More), and launch Split View, Motion Editor, or Focus Mode on the right.",
                    "Assets/UI Images/icon_settings_1785596770795.jpg",
                    center: false
                ));

                steps.Add(new TutorialStep(
                    "Recording",
                    "Side_Sheet",
                    "Capture & Clips",
                    "Switch between Trainee and Coach roles, record or play sessions, smooth IMU sensor noise, compare against a benchmark ghost, or save and load .lsc motion clips.",
                    "Assets/UI Images/icon_recording_1785596757220.jpg",
                    center: false
                ));

                steps.Add(new TutorialStep(
                    "Timeline",
                    "Bottom_Playback_Dock",
                    "Unified Playback Dock & Jog Dial",
                    "Scrub frames smoothly with the timeline bar, press Space to Play/Pause, step frame-by-frame (< 1f / 1f >), jump between 3D note pins, tag Key Poses, or tap 'Dial ▾' for the precision Jog-Shuttle wheel.",
                    "Assets/UI Images/timeline_icon.jpg",
                    center: false
                ));

                steps.Add(new TutorialStep(
                    "Annotation",
                    "Side_Sheet",
                    "3D Spatial Annotations",
                    "Click 'Capture 3D Pin (O)' to freeze a key pose, enter your coaching title and note, and click directly on the 3D athlete to attach an interactive viewpoint pin.",
                    "Assets/UI Images/icon_annotation.jpg",
                    center: false
                ));

                steps.Add(new TutorialStep(
                    "Analytics",
                    "Side_Sheet",
                    "Live Motion Metrics",
                    "Compare real-time Coach vs. Trainee shoulder and arm elevation angles with live delta badges and instant posture coaching feedback.",
                    "Assets/UI Images/motion_analysis_icon.jpg",
                    center: false
                ));

                steps.Add(new TutorialStep(
                    "SplitScreen",
                    "Btn_SplitView",
                    "Coach & Trainee Split View",
                    "Tap 'Split View' anytime to open a synchronized 50/50 side-by-side comparison of Coach and Trainee recordings with locked 3D cameras.",
                    "Assets/UI Images/icon_playback_1785596784886.jpg",
                    center: false
                ));

                steps.Add(new TutorialStep(
                    "VideoEditor",
                    "Btn_VideoEditor",
                    "Motion Video Editor & Trimmer",
                    "Tap 'Editor' in the top bar to open the studio trimmer where you can set In/Out bounds, scrub frame-accurately, and export trimmed .lsc clips.",
                    "Assets/UI Images/timeline_icon.jpg",
                    center: false,
                    actionBtnText: "Open Motion Editor"
                ));

                steps.Add(new TutorialStep(
                    "FocusMode",
                    "Btn_ZenMode",
                    "Declutter & Focus Mode",
                    "Click the active tab again (or the ‹ button) to hide the side sheet while keeping playback visible—or tap 'Focus' in the top bar to hide all UI (press Esc to return).",
                    "Assets/UI Images/icon_settings_1785596770795.jpg",
                    center: false
                ));

                steps.Add(new TutorialStep(
                    "Finish",
                    "",
                    "You're Ready to Coach!",
                    "You now have everything you need to capture, review, and annotate athlete motion. Re-open this guide anytime by tapping '?' in the top bar or pressing F1.",
                    "Assets/UI Images/motion_analysis_icon.jpg",
                    center: true
                ));

                return;
            }

            steps.Add(new TutorialStep(
                "Welcome",
                "",
                "Welcome to LeSoCo Platform",
                "Your AI-assisted 3D motion coaching and rehabilitation suite. Follow this quick interactive tour to discover your essential tools, or click 'Skip Tutorial' anytime to jump right in!",
                "Assets/UI Images/motion_analysis_icon.jpg",
                center: true
            ));

            steps.Add(new TutorialStep(
                "OrbitCamera",
                "",
                "3D Viewport & Camera Navigation",
                "Inspect motions and athlete postures from any angle:\n• Left-Mouse Drag: Orbit around athlete\n• Right-Mouse Drag: Pan the camera\n• Scroll Wheel: Smooth zoom\n• Double-Click: Focus camera on specific joints",
                "Assets/UI Images/icon_playback_1785596784886.jpg",
                center: true
            ));

            steps.Add(new TutorialStep(
                "Recording",
                "RecordingDashboard_AutoBuilt",
                "Recording & Coach Sessions",
                "Record coach benchmark demonstrations or trainee kick attempts. Polish IMU sensor jitter, compare attempts side-by-side, or click RESET to start a clean coaching session.",
                "Assets/UI Images/icon_recording_1785596757220.jpg",
                center: false
            ));

            steps.Add(new TutorialStep(
                "Timeline",
                "Timeline_Collapsible",
                "Motion Timeline & Jog Wheel",
                "Scrub smoothly through captured athlete motions. Press Space to Play/Pause, use the Jog Wheel dial for frame-by-frame precision, or adjust the Speed Ring dial for high-speed slow motion playback.",
                "Assets/UI Images/timeline_icon.jpg",
                center: false
            ));

            steps.Add(new TutorialStep(
                "Annotation",
                "Annotation_Toolbox_AutoBuilt",
                "3D Spatial Coaching Notes",
                "Click '[O] SNAPSHOT' to freeze the exact key pose. Type a critique title and note, then click directly on the 3D athlete model to attach an interactive Sketchfab-style 3D critique pin.",
                "Assets/UI Images/icon_annotation.jpg",
                center: false
            ));

            steps.Add(new TutorialStep(
                "Analytics",
                "Analytics_Dashboard_AutoBuilt",
                "Kinematic Telemetry & Sensors",
                "Monitor real-time joint angles, MSK confidence scores, and injury risk assessments calculated directly from Sony Mocopi sensor streams and kinematics data in under a millisecond.",
                "Assets/UI Images/icon_recording_1785596757220.jpg",
                center: false
            ));

            steps.Add(new TutorialStep(
                "Workspace",
                "Workspace_Menu_AutoBuilt",
                "Custom Workspaces & Docking",
                "Switch layouts instantly between 'Coach Review', 'Biomechanics', and 'Full Screen'. Drag window headers to undock into floating panels, fold them into the parking lot, or expand all at once.",
                "Assets/UI Images/icon_settings_1785596770795.jpg",
                center: false
            ));

            steps.Add(new TutorialStep(
                "VideoEditor",
                "Btn_VideoEditor",
                "Motion Video Editor & Trimmer",
                "Need frame-by-frame precision trimming, motion clip isolation, or slow-motion kinematic review?\n\n• Click 'VIDEO' in the top toolbar (or '🎬 OPEN VIDEO EDITOR' in Workspace Settings) to enter the DaVinci Resolve-styled Video Editor.\n• Set In/Out trim markers, scrub with sub-frame accuracy, inspect 3D athlete kinematics from any angle, and export trimmed .lsc motion clips.",
                "Assets/UI Images/timeline_icon.jpg",
                center: false,
                actionBtnText: "🎬 LAUNCH VIDEO EDITOR"
            ));

            steps.Add(new TutorialStep(
                "HideAll",
                "Btn_FoldAll",
                "Hide All Panels (Declutter View)",
                "Need an unobstructed view of the athlete or trainee during analysis?\n\n• Click 'HIDE ALL' in the top-right toolbar (or 'FOLD ALL' in UI Settings) to immediately fold all open panels into slim header bars or parking slots.\n• You can also use 'ZEN MODE' for completely distraction-free athlete coaching.",
                "Assets/UI Images/icon_settings_1785596770795.jpg",
                center: false
            ));

            steps.Add(new TutorialStep(
                "ShowAll",
                "Btn_UnfoldAll",
                "Show All Panels (Restore Workspace)",
                "Ready to bring your analysis panels and tools back?\n\n• Click 'SHOW ALL' in the top-right toolbar (or 'UNFOLD ALL' in UI Settings) to instantly expand and restore all panels to their full layout at any time.\n• Each panel can also be unfolded or pinned individually.",
                "Assets/UI Images/icon_settings_1785596770795.jpg",
                center: false
            ));

            steps.Add(new TutorialStep(
                "Finish",
                "",
                "You're Ready to Start!",
                "You now know all the core tools to review, record, and annotate athlete movements. You can re-open this tutorial at any time by clicking '? GUIDE' in the top toolbar or pressing F1.",
                "Assets/UI Images/motion_analysis_icon.jpg",
                center: true
            ));
        }

        /// <summary>
        /// Begins or restarts the tutorial walkthrough.
        /// </summary>
        public void LaunchTutorial(bool restartFromBeginning = true, bool immediate = false)
        {
            EnsureUIExists();

            if (restartFromBeginning || currentStepIndex >= steps.Count)
            {
                currentStepIndex = 0;
            }

            isTutorialActive = true;

            // Temporarily disable free orbit camera while tutorial dialog is active
            if (cachedCameraScript == null) cachedCameraScript = FindFirstObjectByType<CoachOrbitCamera>();
            if (cachedCameraScript != null) cachedCameraScript.enabled = false;

            // Make sure all core workspace panels are visible and unfolded
            WorkspaceManager.Instance?.ExpandAll();

            if (overlayRoot != null)
            {
                overlayRoot.SetActive(true);
                overlayRoot.transform.SetAsLastSibling();
            }

            if (immediate)
            {
                if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 1f;
            }
            else
            {
                StartCoroutine(FadeCanvasGroup(overlayCanvasGroup, 0f, 1f, 0.25f));
            }

            ApplyStep(currentStepIndex);

            Debug.Log("[LeSoCo] Tutorial started as the first screen. Press Esc or click 'Skip Tutorial' to exit.");
        }

        /// <summary>
        /// Skips the tutorial immediately.
        /// </summary>
        public void SkipTutorial()
        {
            PlayerPrefs.SetInt(PREF_KEY_COMPLETED, 1);
            PlayerPrefs.Save();

            CloseTutorial();
            Debug.Log("[LeSoCo] Tutorial skipped. Progress saved.");
        }

        /// <summary>
        /// Finishes the tutorial upon completing the final step.
        /// </summary>
        public void FinishTutorial()
        {
            PlayerPrefs.SetInt(PREF_KEY_COMPLETED, 1);
            PlayerPrefs.Save();

            CloseTutorial();
            Debug.Log("[LeSoCo] Tutorial completed! Progress saved.");
        }

        /// <summary>
        /// Immediately dismisses the tutorial without animations or delays (ideal during scene handoffs).
        /// </summary>
        public void DismissTutorialImmediate()
        {
            isTutorialActive = false;
            StopAllCoroutines();
            transitionCoroutine = null;

            if (cachedCameraScript != null)
            {
                cachedCameraScript.enabled = true;
            }

            if (spotlightFrame != null)
            {
                spotlightFrame.gameObject.SetActive(false);
            }

            if (overlayCanvasGroup != null)
            {
                overlayCanvasGroup.alpha = 0f;
            }

            if (overlayRoot != null)
            {
                overlayRoot.SetActive(false);
            }
        }

        public void CloseTutorial()
        {
            isTutorialActive = false;

            // Remember that user has closed/completed the tutorial so it won't auto-popup again
            PlayerPrefs.SetInt(PREF_KEY_COMPLETED, 1);
            PlayerPrefs.Save();

            if (cachedCameraScript != null)
            {
                cachedCameraScript.enabled = true;
            }

            StopAllCoroutinesFor(spotlightFrame);
            if (spotlightFrame != null)
            {
                spotlightFrame.gameObject.SetActive(false);
            }

            if (overlayCanvasGroup != null && overlayRoot != null && overlayRoot.activeInHierarchy)
            {
                StartCoroutine(FadeOutAndHide());
            }
            else if (overlayRoot != null)
            {
                overlayRoot.SetActive(false);
            }
        }

        private IEnumerator FadeOutAndHide()
        {
            yield return FadeCanvasGroup(overlayCanvasGroup, overlayCanvasGroup.alpha, 0f, 0.2f);
            if (overlayRoot != null) overlayRoot.SetActive(false);
        }

        public void OnNextClicked()
        {
            if (currentStepIndex + 1 < steps.Count)
            {
                currentStepIndex++;
                ApplyStep(currentStepIndex);
            }
            else
            {
                FinishTutorial();
            }
        }

        public void OnPrevClicked()
        {
            if (currentStepIndex > 0)
            {
                currentStepIndex--;
                ApplyStep(currentStepIndex);
            }
        }

        /// <summary>
        /// Displays the tutorial content for the given step index.
        /// </summary>
        public void ApplyStep(int index)
        {
            if (index < 0 || index >= steps.Count) return;

            TutorialStep step = steps[index];

            // Auto-switch the Apple Studio Side Sheet tab when spotlighting a tab-specific step
            var studioNav = StudioNavigationController.Instance ?? FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
            if (studioNav != null)
            {
                if (step.stepID == "Recording") studioNav.SelectTab(StudioTab.Capture, openSheet: true, immediate: true);
                else if (step.stepID == "Annotation") studioNav.SelectTab(StudioTab.Annotate, openSheet: true, immediate: true);
                else if (step.stepID == "Analytics") studioNav.SelectTab(StudioTab.Metrics, openSheet: true, immediate: true);
                else if (step.stepID == "Workspace") studioNav.SelectTab(StudioTab.More, openSheet: true, immediate: true);
            }

            // 1. Texts
            if (titleText != null) titleText.text = step.title;
            if (descriptionText != null) descriptionText.text = step.description;
            if (progressText != null) progressText.text = $"Step {index + 1} of {steps.Count}";

            // 2. Progress Bar
            if (progressBarFill != null && progressBarBg != null)
            {
                float progress = steps.Count > 0 ? Mathf.Clamp01((float)(index + 1) / steps.Count) : 0f;
                progressBarFill.anchorMin = new Vector2(0f, 0f);
                progressBarFill.anchorMax = new Vector2(progress, 1f);
                progressBarFill.offsetMin = Vector2.zero;
                progressBarFill.offsetMax = Vector2.zero;
            }

            // 3. Navigation Buttons
            if (prevButton != null)
            {
                prevButton.gameObject.SetActive(index > 0);
            }

            if (nextButtonText != null)
            {
                nextButtonText.text = (index == steps.Count - 1) ? "FINISH TOUR" : "NEXT >";
            }

            // 4. Icon
            ApplyStepIcon(step);

            // 4b. Step-Specific Action Button (e.g. Open Video Editor)
            UpdateStepActionButton(step);

            // 5. Spotlight & Positioning
            UpdateSpotlightAndCard(step);
        }

        private void UpdateStepActionButton(TutorialStep step)
        {
            if (cardActionButton == null) return;

            bool hasAction = !string.IsNullOrEmpty(step.actionButtonText);
            if (cardActionRow != null)
            {
                cardActionRow.SetActive(hasAction);
            }
            else
            {
                cardActionButton.gameObject.SetActive(hasAction);
            }

            if (hasAction)
            {
                if (cardActionButtonText != null) cardActionButtonText.text = step.actionButtonText;
                cardActionButton.onClick.RemoveAllListeners();

                if (step.stepID == "VideoEditor")
                {
                    cardActionButton.onClick.AddListener(OnLaunchVideoEditorFromTutorial);
                }
            }

            if (cardRect != null)
            {
                cardRect.sizeDelta = new Vector2(430f, 440f);
            }
        }

        public void OnLaunchVideoEditorFromTutorial()
        {
            PlayerPrefs.SetInt(PREF_KEY_RESUME_STEP, currentStepIndex);
            PlayerPrefs.Save();

            CloseTutorial();
            LeSoCo.VideoEditor.VideoEditorController.OpenVideoEditor();
        }

        private void ApplyStepIcon(TutorialStep step)
        {
            if (iconImage == null) return;

            if (step.iconSprite != null)
            {
                iconImage.sprite = step.iconSprite;
                iconImage.gameObject.SetActive(true);
                return;
            }

#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(step.iconPath))
            {
                Sprite s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(step.iconPath);
                if (s == null)
                {
                    Texture2D tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(step.iconPath);
                    if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
                if (s != null)
                {
                    iconImage.sprite = s;
                    iconImage.gameObject.SetActive(true);
                    return;
                }
            }
#endif
            iconImage.gameObject.SetActive(false);
        }

        public GameObject FindTargetObject(string targetName)
        {
            if (string.IsNullOrEmpty(targetName)) return null;

            // Direct search
            GameObject go = GameObject.Find(targetName);
            if (go != null) return go;

            // Known aliases for Video Editor
            if (targetName == "Btn_VideoEditor" || targetName == "VideoEditor_Btn" || targetName == "VideoEditor")
            {
                go = GameObject.Find("Btn_VideoEditor") ?? GameObject.Find("VideoEditor_Btn") ?? GameObject.Find("Global_Toolbar");
                if (go != null) return go;
            }
            // Known aliases for Split Screen
            else if (targetName == "Btn_SplitScreen" || targetName == "Btn_SplitView" || targetName == "SplitScreen_Btn" || targetName == "SplitScreen")
            {
                go = GameObject.Find("Btn_SplitView") ?? GameObject.Find("Btn_SplitScreen") ?? GameObject.Find("SplitScreen_Btn") ?? GameObject.Find("Global_Toolbar");
                if (go != null) return go;
            }
            // Known aliases for Hide All / Focus Mode
            else if (targetName == "Btn_FoldAll" || targetName == "Btn_ZenMode" || targetName == "FoldAll_Btn" || targetName == "HideAll_Btn")
            {
                go = GameObject.Find("Btn_ZenMode") ?? GameObject.Find("Btn_FoldAll") ?? GameObject.Find("FoldAll_Btn") ?? GameObject.Find("HideAll_Btn") ?? GameObject.Find("Global_Toolbar");
                if (go != null) return go;
            }
            // Known aliases for Show All
            else if (targetName == "Btn_UnfoldAll" || targetName == "UnfoldAll_Btn")
            {
                go = GameObject.Find("Btn_UnfoldAll") ?? GameObject.Find("UnfoldAll_Btn") ?? GameObject.Find("Global_Toolbar");
                if (go != null) return go;
            }

            // Canvas children recursive search (in case of inactive parents/children)
            Canvas canvas = targetCanvas != null ? targetCanvas : FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform[] transforms = canvas.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    if (transforms[i] != null && transforms[i].gameObject.name.Equals(targetName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return transforms[i].gameObject;
                    }
                }
            }

            return null;
        }

        private void UpdateSpotlightAndCard(TutorialStep step)
        {
            if (overlayRoot == null) return;

            // Keep tutorial card anchored cleanly at the center so it never moves between steps
            if (cardRect != null)
            {
                cardRect.anchoredPosition = Vector2.zero;
            }

            RectTransform overlayRect = overlayRoot.GetComponent<RectTransform>();
            GameObject targetGO = FindTargetObject(step.targetObjectName);

            // Unfold target panel if folded
            if (targetGO != null)
            {
                DockablePanel dp = targetGO.GetComponentInParent<DockablePanel>();
                if (dp != null && dp.IsFolded)
                {
                    dp.ToggleFold();
                }

                SubPanelSlider sps = targetGO.GetComponentInParent<SubPanelSlider>();
                if (sps != null)
                {
                    if (!sps.IsVisible) sps.Expand();
                    if (sps.IsFolded) sps.ToggleFold();
                }
            }

            if (targetGO != null && targetGO.activeInHierarchy && !step.isCenterCard)
            {
                RectTransform tRect = targetGO.GetComponent<RectTransform>();
                if (tRect != null)
                {
                    Vector3[] corners = new Vector3[4];
                    tRect.GetWorldCorners(corners);

                    Vector2 min = overlayRect.InverseTransformPoint(corners[0]);
                    Vector2 max = overlayRect.InverseTransformPoint(corners[2]);

                    float pad = 12f;
                    Vector2 targetSize = new Vector2(
                        Mathf.Max(Mathf.Abs(max.x - min.x) + pad * 2, 110f),
                        Mathf.Max(Mathf.Abs(max.y - min.y) + pad * 2, 44f)
                    );
                    Vector2 targetCenter = (min + max) * 0.5f;

                    if (fullScrim != null) fullScrim.gameObject.SetActive(false);
                    if (scrimTop != null) scrimTop.gameObject.SetActive(true);
                    if (scrimBottom != null) scrimBottom.gameObject.SetActive(true);
                    if (scrimLeft != null) scrimLeft.gameObject.SetActive(true);
                    if (scrimRight != null) scrimRight.gameObject.SetActive(true);

                    if (spotlightFrame != null)
                    {
                        spotlightFrame.gameObject.SetActive(true);
                        StartTransition(spotlightFrame, targetCenter, targetSize);
                    }

                    if (spotlightBadgeText != null)
                    {
                        string badgeName = step.title;
                        if (badgeName.Length > 24) badgeName = badgeName.Substring(0, 24) + "...";
                        spotlightBadgeText.text = $"TARGET: {badgeName.ToUpper()}";
                    }
                    return;
                }
            }

            // Centered Fallback
            if (fullScrim != null) fullScrim.gameObject.SetActive(true);
            if (scrimTop != null) scrimTop.gameObject.SetActive(false);
            if (scrimBottom != null) scrimBottom.gameObject.SetActive(false);
            if (scrimLeft != null) scrimLeft.gameObject.SetActive(false);
            if (scrimRight != null) scrimRight.gameObject.SetActive(false);

            StopAllCoroutinesFor(spotlightFrame);
            if (spotlightFrame != null)
            {
                spotlightFrame.gameObject.SetActive(false);
            }
        }

        private void UpdateScrimQuads(Vector2 center, Vector2 size)
        {
            if (overlayRoot == null) return;
            RectTransform overlayRect = overlayRoot.GetComponent<RectTransform>();
            float screenW = overlayRect.rect.width > 0 ? overlayRect.rect.width : Screen.width;
            float screenH = overlayRect.rect.height > 0 ? overlayRect.rect.height : Screen.height;
            float halfW = screenW * 0.5f;
            float halfH = screenH * 0.5f;

            float xMin = center.x - size.x * 0.5f;
            float xMax = center.x + size.x * 0.5f;
            float yMin = center.y - size.y * 0.5f;
            float yMax = center.y + size.y * 0.5f;

            // Top scrim: from screen top down to yMax
            if (scrimTop != null)
            {
                float topH = Mathf.Max(0f, halfH - yMax);
                scrimTop.anchorMin = new Vector2(0f, 1f);
                scrimTop.anchorMax = new Vector2(1f, 1f);
                scrimTop.pivot = new Vector2(0.5f, 1f);
                scrimTop.anchoredPosition = Vector2.zero;
                scrimTop.sizeDelta = new Vector2(screenW, topH);
            }

            // Bottom scrim: from screen bottom up to yMin
            if (scrimBottom != null)
            {
                float bottomH = Mathf.Max(0f, yMin - (-halfH));
                scrimBottom.anchorMin = new Vector2(0f, 0f);
                scrimBottom.anchorMax = new Vector2(1f, 0f);
                scrimBottom.pivot = new Vector2(0.5f, 0f);
                scrimBottom.anchoredPosition = Vector2.zero;
                scrimBottom.sizeDelta = new Vector2(screenW, bottomH);
            }

            // Left scrim: between yMin and yMax, from screen left to xMin
            if (scrimLeft != null)
            {
                float leftW = Mathf.Max(0f, xMin - (-halfW));
                float midH = Mathf.Max(0f, yMax - yMin);
                scrimLeft.anchorMin = new Vector2(0f, 0.5f);
                scrimLeft.anchorMax = new Vector2(0f, 0.5f);
                scrimLeft.pivot = new Vector2(0f, 0.5f);
                scrimLeft.anchoredPosition = new Vector2(0f, center.y);
                scrimLeft.sizeDelta = new Vector2(leftW, midH);
            }

            // Right scrim: between yMin and yMax, from xMax to screen right
            if (scrimRight != null)
            {
                float rightW = Mathf.Max(0f, halfW - xMax);
                float midH = Mathf.Max(0f, yMax - yMin);
                scrimRight.anchorMin = new Vector2(1f, 0.5f);
                scrimRight.anchorMax = new Vector2(1f, 0.5f);
                scrimRight.pivot = new Vector2(1f, 0.5f);
                scrimRight.anchoredPosition = new Vector2(0f, center.y);
                scrimRight.sizeDelta = new Vector2(rightW, midH);
            }
        }

        private void StartTransition(RectTransform targetRect, Vector2 toPos, Vector2 toSize)
        {
            if (targetRect == null) return;
            StopAllCoroutinesFor(targetRect);
            Coroutine routine = StartCoroutine(LerpRectRoutine(targetRect, toPos, toSize, 0.28f));
            if (targetRect == spotlightFrame)
            {
                transitionCoroutine = routine;
            }
        }

        private IEnumerator LerpRectRoutine(RectTransform rect, Vector2 toPos, Vector2 toSize, float duration)
        {
            Vector2 fromPos = rect.anchoredPosition;
            Vector2 fromSize = rect.sizeDelta;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                if (rect != null)
                {
                    rect.anchoredPosition = Vector2.Lerp(fromPos, toPos, t);
                    rect.sizeDelta = Vector2.Lerp(fromSize, toSize, t);
                    if (rect == spotlightFrame)
                    {
                        UpdateScrimQuads(rect.anchoredPosition, rect.sizeDelta);
                    }
                }
                yield return null;
            }

            if (rect != null)
            {
                rect.anchoredPosition = toPos;
                rect.sizeDelta = toSize;
                if (rect == spotlightFrame)
                {
                    UpdateScrimQuads(toPos, toSize);
                }
            }

            if (rect == spotlightFrame)
            {
                transitionCoroutine = null;
            }
        }

        private void StopAllCoroutinesFor(RectTransform rect)
        {
            if (rect == spotlightFrame && transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
                transitionCoroutine = null;
            }
        }

        private IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
        {
            if (cg == null) yield break;
            float elapsed = 0f;
            cg.alpha = from;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Lerp(from, to, elapsed / duration);
                yield return null;
            }
            cg.alpha = to;
        }

        /// <summary>
        /// Procedurally constructs the Tutorial Overlay hierarchy if not already built in scene.
        /// </summary>
        public void EnsureUIExists()
        {
            if (targetCanvas == null)
            {
                targetCanvas = FindFirstObjectByType<Canvas>();
                if (targetCanvas == null)
                {
                    GameObject cgo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    targetCanvas = cgo.GetComponent<Canvas>();
                    targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
            }

            if (overlayRoot == null)
            {
                Transform existing = targetCanvas.transform.Find("Onboarding_Tutorial_Overlay");
                if (existing != null)
                {
                    overlayRoot = existing.gameObject;
                }
            }

            // Check if existing overlay needs upgrading to the new outline system
            if (overlayRoot != null)
            {
                BindExistingHierarchy(overlayRoot);
                if (scrimTop == null || outlineBorderImages == null || outlineBorderImages.Count == 0)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(overlayRoot);
                    }
                    else
                    {
                        DestroyImmediate(overlayRoot);
                    }
                    overlayRoot = null;
                }
            }

            if (overlayRoot == null)
            {
                BuildUIHierarchy();
            }
        }

        private void BindExistingHierarchy(GameObject root)
        {
            overlayCanvasGroup = root.GetComponent<CanvasGroup>();
            Transform bg = root.transform.Find("Backdrop_Scrim");
            if (bg != null)
            {
                backdropImage = bg.GetComponent<Image>();
                Transform fs = bg.Find("Full_Scrim");
                if (fs != null) fullScrim = fs.GetComponent<Image>();
                else fullScrim = backdropImage;

                Transform st = bg.Find("Scrim_Top");
                if (st != null) scrimTop = st.GetComponent<RectTransform>();
                Transform sb = bg.Find("Scrim_Bottom");
                if (sb != null) scrimBottom = sb.GetComponent<RectTransform>();
                Transform sl = bg.Find("Scrim_Left");
                if (sl != null) scrimLeft = sl.GetComponent<RectTransform>();
                Transform sr = bg.Find("Scrim_Right");
                if (sr != null) scrimRight = sr.GetComponent<RectTransform>();
            }

            Transform sf = root.transform.Find("Spotlight_Frame");
            if (sf != null)
            {
                spotlightFrame = sf.GetComponent<RectTransform>();
                spotlightImage = sf.GetComponent<Image>();
                spotlightOutline = sf.GetComponent<Outline>();

                outlineBorderImages.Clear();
                Transform borders = sf.Find("Borders_Container");
                if (borders != null)
                {
                    foreach (Transform child in borders)
                    {
                        Image img = child.GetComponent<Image>();
                        if (img != null) outlineBorderImages.Add(img);
                    }
                }

                outlineCornerImages.Clear();
                Transform corners = sf.Find("Corners_Container");
                if (corners != null)
                {
                    foreach (Transform child in corners)
                    {
                        Image img = child.GetComponent<Image>();
                        if (img != null) outlineCornerImages.Add(img);
                    }
                }

                outlineHaloImages.Clear();
                Transform halo = sf.Find("Halo_Container");
                if (halo != null)
                {
                    foreach (Transform child in halo)
                    {
                        Image img = child.GetComponent<Image>();
                        if (img != null) outlineHaloImages.Add(img);
                    }
                }

                Transform badge = sf.Find("Spotlight_Badge");
                if (badge != null)
                {
                    Transform dot = badge.Find("Dot");
                    if (dot != null) spotlightBadgeDot = dot.GetComponent<Image>();
                    Transform lbl = badge.Find("Label");
                    if (lbl != null) spotlightBadgeText = lbl.GetComponent<TextMeshProUGUI>();
                }
            }

            Transform c = root.transform.Find("Tutorial_Card");
            if (c != null)
            {
                cardRect = c.GetComponent<RectTransform>();
                cardBackgroundImage = c.GetComponent<Image>();

                Transform badge = c.Find("Header_Row/Badge_Text");
                if (badge != null) badgeText = badge.GetComponent<TextMeshProUGUI>();

                Transform icon = c.Find("Header_Row/Icon_Frame/Icon");
                if (icon != null) iconImage = icon.GetComponent<Image>();

                Transform close = c.Find("Header_Row/Btn_Close");
                if (close != null)
                {
                    closeButton = close.GetComponent<Button>();
                    closeButton.onClick.RemoveAllListeners();
                    closeButton.onClick.AddListener(SkipTutorial);
                }

                Transform title = c.Find("Body/Title");
                if (title != null) titleText = title.GetComponent<TextMeshProUGUI>();

                Transform desc = c.Find("Body/Description");
                if (desc != null) descriptionText = desc.GetComponent<TextMeshProUGUI>();

                Transform actRow = c.Find("Body/Action_Button_Row");
                if (actRow != null)
                {
                    cardActionRow = actRow.gameObject;
                    cardActionButton = actRow.GetComponentInChildren<Button>();
                    if (cardActionButton != null)
                    {
                        cardActionButtonText = cardActionButton.GetComponentInChildren<TextMeshProUGUI>();
                    }
                }

                Transform prog = c.Find("Footer/Progress_Row/Progress_Text");
                if (prog != null) progressText = prog.GetComponent<TextMeshProUGUI>();

                Transform pBg = c.Find("Footer/Progress_Row/Progress_Bar_Bg");
                if (pBg != null) progressBarBg = pBg.GetComponent<RectTransform>();

                Transform pFill = c.Find("Footer/Progress_Row/Progress_Bar_Bg/Fill");
                if (pFill != null) progressBarFill = pFill.GetComponent<RectTransform>();

                Transform skip = c.Find("Footer/Buttons_Row/Btn_Skip");
                if (skip != null)
                {
                    skipButton = skip.GetComponent<Button>();
                    skipButton.onClick.RemoveAllListeners();
                    skipButton.onClick.AddListener(SkipTutorial);
                }

                Transform prev = c.Find("Footer/Buttons_Row/Btn_Prev");
                if (prev != null)
                {
                    prevButton = prev.GetComponent<Button>();
                    prevButton.onClick.RemoveAllListeners();
                    prevButton.onClick.AddListener(OnPrevClicked);
                }

                Transform next = c.Find("Footer/Buttons_Row/Btn_Next");
                if (next != null)
                {
                    nextButton = next.GetComponent<Button>();
                    nextButton.onClick.RemoveAllListeners();
                    nextButton.onClick.AddListener(OnNextClicked);
                    nextButtonText = next.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
        }

        private void BuildUIHierarchy()
        {
            // 1. Overlay Root (Full Screen)
            overlayRoot = new GameObject("Onboarding_Tutorial_Overlay", typeof(RectTransform), typeof(CanvasGroup));
            overlayRoot.transform.SetParent(targetCanvas.transform, false);
            overlayRoot.transform.SetAsLastSibling(); // Ensure on top of all other panels

            // Dedicated Canvas so the tutorial modal and backdrop always stay on top of all workspace panels
            Canvas overlayCanvas = overlayRoot.AddComponent<Canvas>();
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = 1000;
            overlayRoot.AddComponent<GraphicRaycaster>();

            RectTransform rootRect = overlayRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            overlayCanvasGroup = overlayRoot.GetComponent<CanvasGroup>();

            // 2. Backdrop Scrim (4-quad hole cutout + full scrim fallback)
            GameObject backdropGO = new GameObject("Backdrop_Scrim", typeof(RectTransform));
            backdropGO.transform.SetParent(overlayRoot.transform, false);
            RectTransform bgRect = backdropGO.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;

            Color scrimCol = new Color(0.06f, 0.08f, 0.12f, 0.74f);

            GameObject fullGO = new GameObject("Full_Scrim", typeof(RectTransform), typeof(Image));
            fullGO.transform.SetParent(backdropGO.transform, false);
            RectTransform fullRect = fullGO.GetComponent<RectTransform>();
            fullRect.anchorMin = Vector2.zero;
            fullRect.anchorMax = Vector2.one;
            fullRect.offsetMin = Vector2.zero;
            fullRect.offsetMax = Vector2.zero;
            fullScrim = fullGO.GetComponent<Image>();
            fullScrim.color = scrimCol;
            fullScrim.raycastTarget = true;
            backdropImage = fullScrim;

            scrimTop = CreateScrimQuad("Scrim_Top", backdropGO.transform, scrimCol);
            scrimBottom = CreateScrimQuad("Scrim_Bottom", backdropGO.transform, scrimCol);
            scrimLeft = CreateScrimQuad("Scrim_Left", backdropGO.transform, scrimCol);
            scrimRight = CreateScrimQuad("Scrim_Right", backdropGO.transform, scrimCol);

            scrimTop.gameObject.SetActive(false);
            scrimBottom.gameObject.SetActive(false);
            scrimLeft.gameObject.SetActive(false);
            scrimRight.gameObject.SetActive(false);

            // 3. Spotlight Bounding Frame (Hollow glowing outline with corners and tag)
            GameObject spotGO = new GameObject("Spotlight_Frame", typeof(RectTransform));
            spotGO.transform.SetParent(overlayRoot.transform, false);
            spotlightFrame = spotGO.GetComponent<RectTransform>();
            spotlightFrame.anchorMin = new Vector2(0.5f, 0.5f);
            spotlightFrame.anchorMax = new Vector2(0.5f, 0.5f);
            spotlightFrame.pivot = new Vector2(0.5f, 0.5f);
            spotlightFrame.sizeDelta = new Vector2(300, 200);

            // Click blocker (transparent, prevents clicking target elements while in tutorial)
            GameObject blockerGO = new GameObject("Center_Blocker", typeof(RectTransform), typeof(Image));
            blockerGO.transform.SetParent(spotGO.transform, false);
            RectTransform blkRect = blockerGO.GetComponent<RectTransform>();
            blkRect.anchorMin = Vector2.zero;
            blkRect.anchorMax = Vector2.one;
            blkRect.offsetMin = Vector2.zero;
            blkRect.offsetMax = Vector2.zero;
            spotlightImage = blockerGO.GetComponent<Image>();
            spotlightImage.color = new Color(0f, 0f, 0f, 0.001f);
            spotlightImage.raycastTarget = true;

            // Halo Container (Soft outer glow)
            outlineHaloImages.Clear();
            GameObject haloGO = new GameObject("Halo_Container", typeof(RectTransform));
            haloGO.transform.SetParent(spotGO.transform, false);
            RectTransform haloRect = haloGO.GetComponent<RectTransform>();
            haloRect.anchorMin = Vector2.zero;
            haloRect.anchorMax = Vector2.one;
            haloRect.offsetMin = Vector2.zero;
            haloRect.offsetMax = Vector2.zero;

            outlineHaloImages.Add(CreateHaloBorder("Halo_Top", haloGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(14f, 6f), Vector2.zero));
            outlineHaloImages.Add(CreateHaloBorder("Halo_Bottom", haloGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(14f, 6f), Vector2.zero));
            outlineHaloImages.Add(CreateHaloBorder("Halo_Left", haloGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(6f, 14f), Vector2.zero));
            outlineHaloImages.Add(CreateHaloBorder("Halo_Right", haloGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 14f), Vector2.zero));

            // Borders Container (Solid vibrant outline)
            outlineBorderImages.Clear();
            GameObject bordersGO = new GameObject("Borders_Container", typeof(RectTransform));
            bordersGO.transform.SetParent(spotGO.transform, false);
            RectTransform bordRect = bordersGO.GetComponent<RectTransform>();
            bordRect.anchorMin = Vector2.zero;
            bordRect.anchorMax = Vector2.one;
            bordRect.offsetMin = Vector2.zero;
            bordRect.offsetMax = Vector2.zero;

            outlineBorderImages.Add(CreateOutlineBorder("Border_Top", bordersGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 3.5f), Vector2.zero));
            outlineBorderImages.Add(CreateOutlineBorder("Border_Bottom", bordersGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3.5f), Vector2.zero));
            outlineBorderImages.Add(CreateOutlineBorder("Border_Left", bordersGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3.5f, 0f), Vector2.zero));
            outlineBorderImages.Add(CreateOutlineBorder("Border_Right", bordersGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(3.5f, 0f), Vector2.zero));

            // Corners Container (High-tech corner brackets)
            outlineCornerImages.Clear();
            GameObject cornersGO = new GameObject("Corners_Container", typeof(RectTransform));
            cornersGO.transform.SetParent(spotGO.transform, false);
            RectTransform crnRect = cornersGO.GetComponent<RectTransform>();
            crnRect.anchorMin = Vector2.zero;
            crnRect.anchorMax = Vector2.one;
            crnRect.offsetMin = Vector2.zero;
            crnRect.offsetMax = Vector2.zero;

            // TL
            outlineCornerImages.Add(CreateCornerBracket("TL_H", cornersGO.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, 4.5f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("TL_V", cornersGO.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4.5f, 22f), Vector2.zero));
            // TR
            outlineCornerImages.Add(CreateCornerBracket("TR_H", cornersGO.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(22f, 4.5f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("TR_V", cornersGO.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(4.5f, 22f), Vector2.zero));
            // BL
            outlineCornerImages.Add(CreateCornerBracket("BL_H", cornersGO.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 4.5f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("BL_V", cornersGO.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4.5f, 22f), Vector2.zero));
            // BR
            outlineCornerImages.Add(CreateCornerBracket("BR_H", cornersGO.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(22f, 4.5f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("BR_V", cornersGO.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(4.5f, 22f), Vector2.zero));

            // Spotlight Badge Tag (Target Name indicator)
            GameObject badgeTagGO = new GameObject("Spotlight_Badge", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            badgeTagGO.transform.SetParent(spotGO.transform, false);
            RectTransform bdgRect = badgeTagGO.GetComponent<RectTransform>();
            bdgRect.anchorMin = new Vector2(0f, 1f);
            bdgRect.anchorMax = new Vector2(0f, 1f);
            bdgRect.pivot = new Vector2(0f, 0f);
            bdgRect.anchoredPosition = new Vector2(0f, 8f);
            bdgRect.sizeDelta = new Vector2(230f, 26f);

            Image bdgImg = badgeTagGO.GetComponent<Image>();
            bdgImg.color = new Color(0.04f, 0.07f, 0.12f, 0.94f);

            HorizontalLayoutGroup bHLG = badgeTagGO.GetComponent<HorizontalLayoutGroup>();
            bHLG.padding = new RectOffset(10, 10, 0, 0);
            bHLG.spacing = 8f;
            bHLG.childControlWidth = false;
            bHLG.childControlHeight = true;
            bHLG.childForceExpandWidth = false;
            bHLG.childForceExpandHeight = false;

            GameObject dotGO = new GameObject("Dot", typeof(RectTransform), typeof(Image));
            dotGO.transform.SetParent(badgeTagGO.transform, false);
            RectTransform dotRect = dotGO.GetComponent<RectTransform>();
            dotRect.sizeDelta = new Vector2(8f, 8f);
            spotlightBadgeDot = dotGO.GetComponent<Image>();
            spotlightBadgeDot.color = new Color(0f, 0.85f, 1f, 1f);

            GameObject tagTxtGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            tagTxtGO.transform.SetParent(badgeTagGO.transform, false);
            RectTransform ttRect = tagTxtGO.GetComponent<RectTransform>();
            ttRect.sizeDelta = new Vector2(200f, 26f);
            spotlightBadgeText = tagTxtGO.GetComponent<TextMeshProUGUI>();
            spotlightBadgeText.text = "TARGET: TIMELINE";
            spotlightBadgeText.fontSize = 10.5f;
            spotlightBadgeText.fontStyle = FontStyles.Bold;
            spotlightBadgeText.color = new Color(0f, 0.88f, 1f);
            spotlightBadgeText.alignment = TextAlignmentOptions.MidlineLeft;

            spotGO.SetActive(false);

            // 4. Tutorial Card (Crisp White Modal)
            GameObject cardGO = new GameObject("Tutorial_Card", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
            cardGO.transform.SetParent(overlayRoot.transform, false);
            cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(430f, 440f);

            cardBackgroundImage = cardGO.GetComponent<Image>();
            cardBackgroundImage.color = new Color(0.98f, 0.985f, 1.0f); // Clean white card
            cardBackgroundImage.sprite = ModernUITheme.GetVectorCardSprite();
            cardBackgroundImage.type = Image.Type.Sliced;
            cardBackgroundImage.pixelsPerUnitMultiplier = 1f;
            // Soft drop-shadow outline
            Outline cardShadow = cardGO.GetComponent<Outline>();
            cardShadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            cardShadow.effectDistance = new Vector2(2f, -3f);

            VerticalLayoutGroup cardVLG = cardGO.GetComponent<VerticalLayoutGroup>();
            cardVLG.padding = new RectOffset(24, 24, 20, 20);
            cardVLG.spacing = 14f;
            cardVLG.childControlWidth = true;
            cardVLG.childControlHeight = true;
            cardVLG.childForceExpandWidth = true;
            cardVLG.childForceExpandHeight = false;

            // --- HEADER ROW (Badge + Close Button) ---
            GameObject headerRow = new GameObject("Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerRow.transform.SetParent(cardGO.transform, false);
            headerRow.GetComponent<LayoutElement>().minHeight = 36f;
            HorizontalLayoutGroup headerHLG = headerRow.GetComponent<HorizontalLayoutGroup>();
            headerHLG.childControlWidth = true;
            headerHLG.childControlHeight = true;
            headerHLG.childForceExpandWidth = false;
            headerHLG.childForceExpandHeight = false;
            headerHLG.spacing = 10f;

            // Icon Frame
            GameObject iconFrameGO = new GameObject("Icon_Frame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconFrameGO.transform.SetParent(headerRow.transform, false);
            iconFrameGO.GetComponent<LayoutElement>().preferredWidth = 34f;
            iconFrameGO.GetComponent<LayoutElement>().preferredHeight = 34f;
            Image ifImg = iconFrameGO.GetComponent<Image>();
            ifImg.color = new Color(0.90f, 0.94f, 1f); // Pale blue circle
            ifImg.sprite = ModernUITheme.GetVectorCircleSprite();
            GameObject iconInner = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconInner.transform.SetParent(iconFrameGO.transform, false);
            RectTransform iconInnerRect = iconInner.GetComponent<RectTransform>();
            iconInnerRect.anchorMin = new Vector2(0.18f, 0.18f);
            iconInnerRect.anchorMax = new Vector2(0.82f, 0.82f);
            iconInnerRect.offsetMin = iconInnerRect.offsetMax = Vector2.zero;
            iconImage = iconInner.GetComponent<Image>();
            iconImage.preserveAspect = true;

            // Badge Text
            GameObject badgeGO = new GameObject("Badge_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            badgeGO.transform.SetParent(headerRow.transform, false);
            LayoutElement badgeLE = badgeGO.GetComponent<LayoutElement>();
            badgeLE.flexibleWidth = 1f;
            badgeLE.preferredHeight = 34f;
            badgeText = badgeGO.GetComponent<TextMeshProUGUI>();
            badgeText.text = "FEATURE GUIDE";
            badgeText.fontSize = 11.5f;
            badgeText.fontStyle = FontStyles.Bold;
            badgeText.color = new Color(0.18f, 0.45f, 0.92f); // Vibrant blue
            badgeText.alignment = TextAlignmentOptions.MidlineLeft;

            // Close Button ('X')
            GameObject closeGO = new GameObject("Btn_Close", typeof(RectTransform), typeof(Button), typeof(LayoutElement));
            closeGO.transform.SetParent(headerRow.transform, false);
            closeGO.GetComponent<LayoutElement>().preferredWidth = 32f;
            closeGO.GetComponent<LayoutElement>().preferredHeight = 32f;
            closeButton = closeGO.GetComponent<Button>();
            closeButton.onClick.AddListener(SkipTutorial);

            GameObject closeTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            closeTxtGO.transform.SetParent(closeGO.transform, false);
            RectTransform ctRect = closeTxtGO.GetComponent<RectTransform>();
            ctRect.anchorMin = Vector2.zero; ctRect.anchorMax = Vector2.one;
            ctRect.offsetMin = ctRect.offsetMax = Vector2.zero;
            TextMeshProUGUI closeTMP = closeTxtGO.GetComponent<TextMeshProUGUI>();
            closeTMP.text = "X";
            closeTMP.fontSize = 15f;
            closeTMP.fontStyle = FontStyles.Bold;
            closeTMP.color = new Color(0.6f, 0.65f, 0.75f);
            closeTMP.alignment = TextAlignmentOptions.Center;

            // --- BODY (Title & Description) ---
            GameObject bodyGO = new GameObject("Body", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            bodyGO.transform.SetParent(cardGO.transform, false);
            bodyGO.GetComponent<LayoutElement>().flexibleHeight = 1f;
            VerticalLayoutGroup bodyVLG = bodyGO.GetComponent<VerticalLayoutGroup>();
            bodyVLG.spacing = 8f;
            bodyVLG.childControlWidth = true;
            bodyVLG.childControlHeight = true;
            bodyVLG.childForceExpandWidth = true;
            bodyVLG.childForceExpandHeight = false;

            GameObject titleGO = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            titleGO.transform.SetParent(bodyGO.transform, false);
            titleGO.GetComponent<LayoutElement>().minHeight = 28f;
            titleText = titleGO.GetComponent<TextMeshProUGUI>();
            titleText.text = "Welcome to LeSoCo";
            titleText.fontSize = 17f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = new Color(0.08f, 0.12f, 0.22f); // Deep slate
            titleText.alignment = TextAlignmentOptions.Left;

            GameObject descGO = new GameObject("Description", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            descGO.transform.SetParent(bodyGO.transform, false);
            descGO.GetComponent<LayoutElement>().minHeight = 75f;
            descGO.GetComponent<LayoutElement>().flexibleHeight = 1f;
            descriptionText = descGO.GetComponent<TextMeshProUGUI>();
            descriptionText.text = "Explore the essential features of your 3D coaching suite.";
            descriptionText.fontSize = 12.5f;
            descriptionText.lineSpacing = 12f;
            descriptionText.color = new Color(0.28f, 0.35f, 0.45f); // Medium slate
            descriptionText.alignment = TextAlignmentOptions.TopLeft;

            // Step Action Button Row (Optional interactive button, e.g. Launch Video Editor)
            GameObject actRowGO = new GameObject("Action_Button_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            actRowGO.transform.SetParent(bodyGO.transform, false);
            LayoutElement actLE = actRowGO.GetComponent<LayoutElement>();
            actLE.minHeight = 36f;
            actLE.preferredHeight = 36f;
            actLE.flexibleWidth = 1f;

            HorizontalLayoutGroup actHLG = actRowGO.GetComponent<HorizontalLayoutGroup>();
            actHLG.childControlWidth = true;
            actHLG.childControlHeight = true;
            actHLG.childForceExpandWidth = true;
            actHLG.childForceExpandHeight = false;

            GameObject actBtnGO = CreateStyledButton("Btn_StepAction", "🎬 LAUNCH VIDEO EDITOR", actRowGO.transform, ModernUITheme.BtnSnapshot, Color.white, 240f);
            ModernUITheme.ApplyButtonOutline(actBtnGO, new Color(0.39f, 0.28f, 0.75f, 0.6f));
            cardActionButton = actBtnGO.GetComponent<Button>();
            cardActionButtonText = actBtnGO.GetComponentInChildren<TextMeshProUGUI>();
            cardActionRow = actRowGO;
            cardActionRow.SetActive(false);

            // --- FOOTER (Progress Bar + Action Buttons) ---
            GameObject footerGO = new GameObject("Footer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            footerGO.transform.SetParent(cardGO.transform, false);
            LayoutElement footLE = footerGO.GetComponent<LayoutElement>();
            footLE.minHeight = footLE.preferredHeight = 105f;
            footLE.flexibleHeight = 0f;
            VerticalLayoutGroup footVLG = footerGO.GetComponent<VerticalLayoutGroup>();
            footVLG.spacing = 12f;
            footVLG.childControlWidth = true;
            footVLG.childControlHeight = true;
            footVLG.childForceExpandWidth = true;
            footVLG.childForceExpandHeight = false;

            // Progress Row
            GameObject progRow = new GameObject("Progress_Row", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            progRow.transform.SetParent(footerGO.transform, false);
            LayoutElement progRowLE = progRow.GetComponent<LayoutElement>();
            progRowLE.minHeight = progRowLE.preferredHeight = 25f;
            progRowLE.flexibleHeight = 0f;
            VerticalLayoutGroup progVLG = progRow.GetComponent<VerticalLayoutGroup>();
            progVLG.spacing = 5f;
            progVLG.childControlWidth = true;
            progVLG.childControlHeight = true;
            progVLG.childForceExpandWidth = true;
            progVLG.childForceExpandHeight = false;

            GameObject progTxtGO = new GameObject("Progress_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            progTxtGO.transform.SetParent(progRow.transform, false);
            LayoutElement progTxtLE = progTxtGO.GetComponent<LayoutElement>();
            progTxtLE.minHeight = progTxtLE.preferredHeight = 16f;
            progTxtLE.flexibleHeight = 0f;
            progressText = progTxtGO.GetComponent<TextMeshProUGUI>();
            progressText.text = "Step 1 of 11";
            progressText.fontSize = 11f;
            progressText.fontStyle = FontStyles.Bold;
            progressText.color = new Color(0.48f, 0.55f, 0.68f);
            progressText.alignment = TextAlignmentOptions.MidlineLeft;

            // Progress Bar Background
            GameObject pbBgGO = new GameObject("Progress_Bar_Bg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            pbBgGO.transform.SetParent(progRow.transform, false);
            progressBarBg = pbBgGO.GetComponent<RectTransform>();
            LayoutElement pbBgLE = pbBgGO.GetComponent<LayoutElement>();
            pbBgLE.minHeight = pbBgLE.preferredHeight = 4f;
            pbBgLE.flexibleHeight = 0f;
            pbBgGO.GetComponent<Image>().color = new Color(0.88f, 0.90f, 0.94f); // Light grey bar

            // Progress Bar Fill
            GameObject pbFillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            pbFillGO.transform.SetParent(pbBgGO.transform, false);
            progressBarFill = pbFillGO.GetComponent<RectTransform>();
            progressBarFill.anchorMin = new Vector2(0f, 0f);
            progressBarFill.anchorMax = new Vector2(1f / Mathf.Max(1, steps.Count), 1f);
            progressBarFill.pivot = new Vector2(0f, 0.5f);
            progressBarFill.offsetMin = Vector2.zero;
            progressBarFill.offsetMax = Vector2.zero;
            pbFillGO.GetComponent<Image>().color = new Color(0.18f, 0.48f, 0.95f); // Vibrant blue fill

            // Startup Toggle Row
            GameObject startupRow = new GameObject("Startup_Toggle_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            startupRow.transform.SetParent(footerGO.transform, false);
            LayoutElement startupLE = startupRow.GetComponent<LayoutElement>();
            startupLE.minHeight = startupLE.preferredHeight = 20f;
            startupLE.flexibleHeight = 0f;
            HorizontalLayoutGroup stHLG = startupRow.GetComponent<HorizontalLayoutGroup>();
            stHLG.spacing = 8f;
            stHLG.childControlWidth = false;
            stHLG.childControlHeight = false;
            stHLG.childForceExpandWidth = false;
            stHLG.childForceExpandHeight = false;
            stHLG.childAlignment = TextAnchor.MiddleLeft;

            GameObject chkBoxGO = new GameObject("Checkbox", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            chkBoxGO.transform.SetParent(startupRow.transform, false);
            RectTransform chkRect = chkBoxGO.GetComponent<RectTransform>();
            chkRect.sizeDelta = new Vector2(16f, 16f);
            LayoutElement chkLE = chkBoxGO.GetComponent<LayoutElement>();
            chkLE.minWidth = 16f;
            chkLE.preferredWidth = 16f;
            chkLE.minHeight = 16f;
            chkLE.preferredHeight = 16f;

            Image chkImg = chkBoxGO.GetComponent<Image>();
            chkImg.color = showOnStartup ? new Color(0.18f, 0.48f, 0.95f) : new Color(0.82f, 0.85f, 0.9f);
            chkImg.sprite = ModernUITheme.GetVectorCardSprite();
            chkImg.type = Image.Type.Sliced;

            GameObject checkMarkGO = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            checkMarkGO.transform.SetParent(chkBoxGO.transform, false);
            RectTransform cmRect = checkMarkGO.GetComponent<RectTransform>();
            cmRect.anchorMin = new Vector2(0.15f, 0.15f);
            cmRect.anchorMax = new Vector2(0.85f, 0.85f);
            cmRect.offsetMin = cmRect.offsetMax = Vector2.zero;
            Image cmImg = checkMarkGO.GetComponent<Image>();
            cmImg.color = Color.white;
            cmImg.sprite = ModernUITheme.GetVectorCheckmarkSprite();
            checkMarkGO.SetActive(showOnStartup);

            GameObject stLabelGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            stLabelGO.transform.SetParent(startupRow.transform, false);
            LayoutElement lblLE = stLabelGO.GetComponent<LayoutElement>();
            lblLE.minHeight = 18f;
            lblLE.preferredHeight = 18f;
            TextMeshProUGUI stLabelTMP = stLabelGO.GetComponent<TextMeshProUGUI>();
            stLabelTMP.text = "Show tutorial on startup";
            stLabelTMP.fontSize = 11.5f;
            stLabelTMP.color = new Color(0.45f, 0.52f, 0.65f);
            stLabelTMP.alignment = TextAlignmentOptions.MidlineLeft;

            Button chkBtn = chkBoxGO.GetComponent<Button>();
            chkBtn.onClick.AddListener(() => {
                showOnStartup = !showOnStartup;
                PlayerPrefs.SetInt(PREF_KEY_SHOW_ON_STARTUP, showOnStartup ? 1 : 0);
                PlayerPrefs.Save();
                chkImg.color = showOnStartup ? new Color(0.18f, 0.48f, 0.95f) : new Color(0.82f, 0.85f, 0.9f);
                checkMarkGO.SetActive(showOnStartup);
            });

            // Buttons Row
            GameObject btnRow = new GameObject("Buttons_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            btnRow.transform.SetParent(footerGO.transform, false);
            LayoutElement btnRowLE = btnRow.GetComponent<LayoutElement>();
            btnRowLE.minHeight = btnRowLE.preferredHeight = 36f;
            btnRowLE.flexibleHeight = 0f;
            HorizontalLayoutGroup bRowHLG = btnRow.GetComponent<HorizontalLayoutGroup>();
            bRowHLG.spacing = 10f;
            bRowHLG.childControlWidth = true;
            bRowHLG.childControlHeight = true;
            bRowHLG.childForceExpandWidth = false;
            bRowHLG.childForceExpandHeight = true;

            // [ SKIP TUTORIAL ] Button
            GameObject skipBtnGO = CreateStyledButton("Btn_Skip", "Skip Tutorial", btnRow.transform, new Color(0.92f, 0.94f, 0.97f), new Color(0.4f, 0.45f, 0.55f), 110f);
            skipButton = skipBtnGO.GetComponent<Button>();
            skipButton.onClick.AddListener(SkipTutorial);

            // Spacer
            GameObject spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(btnRow.transform, false);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;

            // [ < PREVIOUS ] Button
            GameObject prevBtnGO = CreateStyledButton("Btn_Prev", "< Previous", btnRow.transform, new Color(0.88f, 0.90f, 0.94f), new Color(0.18f, 0.24f, 0.35f), 95f);
            prevButton = prevBtnGO.GetComponent<Button>();
            prevButton.onClick.AddListener(OnPrevClicked);

            // [ NEXT > ] Button
            GameObject nextBtnGO = CreateStyledButton("Btn_Next", "Next >", btnRow.transform, new Color(0.18f, 0.48f, 0.95f), Color.white, 110f);
            nextButton = nextBtnGO.GetComponent<Button>();
            nextButton.onClick.AddListener(OnNextClicked);
            nextButtonText = nextBtnGO.GetComponentInChildren<TextMeshProUGUI>();

            // Only show immediately on initial startup if not returning from the video editor
            bool isReturning = wasReturningFromEditor ||
                               VideoEditorController.IsReturningFromEditor ||
                               PlayerPrefs.GetInt(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR, 0) == 1 ||
                               CoachTraineeSplitScreenController.IsReturningFromSplitScreen ||
                               PlayerPrefs.GetInt(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN, 0) == 1;

            bool shouldShowImmediately = showOnStartup && !isReturning && isTutorialActive;
            overlayRoot.SetActive(shouldShowImmediately);
            if (overlayCanvasGroup != null)
            {
                overlayCanvasGroup.alpha = shouldShowImmediately ? 1f : 0f;
            }
        }

        private GameObject CreateStyledButton(string name, string text, Transform parent, Color bgColor, Color textColor, float width)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);

            LayoutElement le = btnGO.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 36f;
            le.flexibleWidth = 0f;

            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            img.sprite = ModernUITheme.GetVectorCardSprite();
            img.type = Image.Type.Sliced;
            Button btn = btnGO.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = Color.Lerp(bgColor, Color.white, 0.25f);
            cb.pressedColor = Color.Lerp(bgColor, Color.black, 0.2f);
            btn.colors = cb;

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(btnGO.transform, false);
            RectTransform tr = txtGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = 12f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;

            return btnGO;
        }

        private RectTransform CreateScrimQuad(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = true;
            return go.GetComponent<RectTransform>();
        }

        private Image CreateOutlineBorder(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = anchoredPosition;

            Image img = go.GetComponent<Image>();
            img.color = new Color(0f, 0.85f, 1f, 0.95f);
            img.raycastTarget = false;
            return img;
        }

        private Image CreateHaloBorder(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = anchoredPosition;

            Image img = go.GetComponent<Image>();
            img.color = new Color(0f, 0.7f, 1f, 0.35f);
            img.raycastTarget = false;
            return img;
        }

        private Image CreateCornerBracket(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 anchoredPosition)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPosition;

            Image img = go.GetComponent<Image>();
            img.color = new Color(0.7f, 0.95f, 1f, 1f);
            img.raycastTarget = false;
            return img;
        }
    }
}
