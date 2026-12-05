using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.UI;

namespace LeSoCo.SplitScreen
{
    /// <summary>
    /// Represents a single guided step in the Coach & Trainee Split Screen onboarding walkthrough.
    /// </summary>
    [System.Serializable]
    public class CoachTraineeSplitScreenTutorialStep
    {
        public string stepID;
        public string targetObjectName;
        public string category;
        public string title;
        [TextArea(3, 8)]
        public string description;
        public string iconPath;
        public Sprite iconSprite;
        public bool isCenterCard;
        public Vector2 customOffset;
        public string actionButtonText;
        public Action actionCallback;

        public CoachTraineeSplitScreenTutorialStep(
            string id,
            string targetName,
            string category,
            string title,
            string description,
            string iconPath = "",
            bool center = false,
            Vector2 offset = default,
            string actionText = "",
            Action onAction = null)
        {
            this.stepID = id;
            this.targetObjectName = targetName;
            this.category = category;
            this.title = title;
            this.description = description;
            this.iconPath = iconPath;
            this.isCenterCard = center;
            this.customOffset = offset;
            this.actionButtonText = actionText;
            this.actionCallback = onAction;
        }
    }

    /// <summary>
    /// Interactive Onboarding & Feature Walkthrough System for the Coach & Trainee Split Screen.
    /// Features:
    /// - 4-way cinematic dark scrim cutout with high-precision spotlight tracking
    /// - Pulsing cyan/gold accent glow border and high-tech corner brackets
    /// - DaVinci Resolve Studio-styled obsidian floating tutorial card
    /// - Prominently spotlights the Hide UI button [H], explaining minimalist playback mode & unhide controls
    /// - Step progress indication with animated progress bar
    /// - Keyboard navigation (Left/Right Arrows, Enter, Escape, F1)
    /// - Auto-launches as the very first screen upon entering Split Screen
    /// </summary>
    public class CoachTraineeSplitScreenTutorialController : MonoBehaviour
    {
        public static CoachTraineeSplitScreenTutorialController Instance { get; private set; }

        public const string PREF_KEY_COMPLETED = "LeSoCo_SplitScreenTutorialCompleted";
        public const string PREF_KEY_SHOW_ON_STARTUP = "LeSoCo_SplitScreenTutorialShowOnStartup";

        [Header("Tutorial State")]
        public bool isTutorialActive = false;
        public int currentStepIndex = 0;
        public bool showOnStartup = true;
        public KeyCode shortcutKey = KeyCode.F1;

        [Header("Tutorial Steps")]
        public List<CoachTraineeSplitScreenTutorialStep> steps = new List<CoachTraineeSplitScreenTutorialStep>();

        [Header("UI References")]
        public Canvas targetCanvas;
        public GameObject overlayRoot;
        public CanvasGroup overlayCanvasGroup;

        // Cutout Scrim System
        public Image fullScrim;
        public RectTransform scrimTop;
        public RectTransform scrimBottom;
        public RectTransform scrimLeft;
        public RectTransform scrimRight;

        // Spotlight Frame & Glowing Borders
        public RectTransform spotlightFrame;
        public Image spotlightImage;
        public List<Image> outlineBorderImages = new List<Image>();
        public List<Image> outlineCornerImages = new List<Image>();
        public List<Image> outlineHaloImages = new List<Image>();
        public TextMeshProUGUI spotlightBadgeText;
        public Image spotlightBadgeDot;

        // Floating Card Elements
        public RectTransform cardRect;
        public Image cardBackgroundImage;
        public TextMeshProUGUI categoryBadgeText;
        public TextMeshProUGUI titleText;
        public Image iconImage;
        public TextMeshProUGUI descriptionText;

        // Card Action Button Row
        public GameObject cardActionRow;
        public Button cardActionButton;
        public TextMeshProUGUI cardActionButtonText;

        // Footer & Navigation Controls
        public TextMeshProUGUI progressText;
        public RectTransform progressBarBg;
        public RectTransform progressBarFill;
        public Image startupCheckboxImage;
        public GameObject startupCheckmark;
        public Button skipButton;
        public Button prevButton;
        public Button nextButton;
        public TextMeshProUGUI nextButtonText;
        public Button closeButton;

        // Shortcuts Cheat Sheet Modal
        private GameObject cheatSheetModal;
        private Coroutine spotlightTransitionCoroutine;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(this);
                return;
            }

            // Load startup preference (defaults to 1 = true)
            showOnStartup = PlayerPrefs.GetInt(PREF_KEY_SHOW_ON_STARTUP, 1) == 1;

            if (steps == null || steps.Count == 0)
            {
                PopulateDefaultSteps();
            }
        }

        private void Start()
        {
            EnsureUIExists();

            // Auto-launch tutorial on initial visit if enabled
            bool alreadyCompleted = PlayerPrefs.GetInt(PREF_KEY_COMPLETED, 0) == 1;
            if (showOnStartup && !alreadyCompleted && !isTutorialActive)
            {
                StartCoroutine(AutoLaunchOnStartupRoutine());
            }
        }

        private IEnumerator AutoLaunchOnStartupRoutine()
        {
            // Wait briefly for UI layout initialization and possible session imports
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(0.15f);

            if (!isTutorialActive && overlayRoot != null && !overlayRoot.activeSelf)
            {
                LaunchTutorial(true);
            }
        }

        private void Update()
        {
            // F1 toggles tutorial
            if (Input.GetKeyDown(shortcutKey))
            {
                ToggleTutorial();
                return;
            }

            if (!isTutorialActive) return;

            // Escape closes/skips tutorial
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (cheatSheetModal != null && cheatSheetModal.activeSelf)
                {
                    cheatSheetModal.SetActive(false);
                }
                else
                {
                    SkipTutorial();
                }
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

            // Glowing animated pulsing outline
            if (spotlightFrame != null && spotlightFrame.gameObject.activeInHierarchy)
            {
                UpdateScrimQuads(spotlightFrame.anchoredPosition, spotlightFrame.sizeDelta);

                float pulse = Mathf.PingPong(Time.unscaledTime * 2.2f, 0.35f) + 0.65f;
                Color borderCol = new Color(0.22f, 0.74f, 0.97f, pulse); // Electric Cyan
                Color cornerCol = new Color(0.80f, 0.94f, 1.0f, pulse);
                Color haloCol = new Color(0.15f, 0.50f, 0.85f, pulse * 0.35f);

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

        #region Step Definitions

        public void PopulateDefaultSteps()
        {
            steps.Clear();

            // 1. Welcome Step (Center Modal)
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "Welcome",
                targetName: "",
                category: "SPLIT SCREEN TOUR",
                title: "Coach & Trainee Split Screen",
                description: "Welcome to the dual-view motion comparison suite.\n\n" +
                             "• <b>Left Viewport:</b> Trainee attempt kinematics with live biomechanical telemetry.\n" +
                             "• <b>Right Viewport:</b> Master coach benchmark for gold-standard alignment.\n" +
                             "• <b>Unified Scrubber:</b> Synchronously inspect posture differences frame-by-frame.\n\n" +
                             "Let's take a quick 1-minute guided tour of your essential comparison tools!",
                iconPath: "Assets/UI Images/motion_analysis_icon.jpg",
                center: true,
                offset: Vector2.zero,
                actionText: "START GUIDED TOUR ▶",
                onAction: OnNextClicked
            ));

            // 2. Hide UI Button & Minimalist Scrubbing Mode (CORE REQUESTED STEP)
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "HideUI",
                targetName: "Btn_ToggleUI",
                category: "1 / 8 · IMMERSIVE VIEW",
                title: "Hide UI & Unobstructed 3D View",
                description: "Conceal interface HUDs for a clean, cinematic side-by-side view:\n\n" +
                             "• <b>'👁 HIDE UI  [H]':</b> Click this button or press <b>[H]</b> to conceal the top navbar, trainee card, and coach card.\n" +
                             "• <b>Minimalist Scrubbing:</b> When hidden, <b>only the timeline bar and play button remain</b> at the bottom for an uncluttered review!\n" +
                             "• <b>Unhiding Anytime:</b> Click the floating <b>'👁 UNHIDE UI'</b> button in the top-right corner, press <b>[H]</b>, or double-click the turf!\n" +
                             "• <b>Auto-Hide on Play:</b> Starting playback automatically transitions into immersive mode for unobstructed motion review.",
                iconPath: "Assets/UI Images/icon_playback_1785596784886.jpg",
                center: false,
                offset: new Vector2(0f, -60f),
                actionText: "TEST HIDE UI [H] 👁",
                onAction: () => {
                    var c = CoachTraineeSplitScreenController.Instance;
                    if (c != null)
                    {
                        c.ToggleUIVisibility();
                        if (cardActionButtonText != null)
                        {
                            cardActionButtonText.text = c.isUIHidden ? "RESTORE UI 👁" : "TEST HIDE UI [H] 👁";
                        }
                    }
                }
            ));

            // 3. Dual 3D Orbit Cameras & Camera Sync
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "Cameras",
                targetName: "Btn_SyncCameras",
                category: "2 / 8 · CAMERA NAVIGATION",
                title: "Dual 3D Orbit & Camera Sync",
                description: "Inspect athlete postures, joint alignments, and kicks from any angle:\n\n" +
                             "• <b>Left / Right Drag:</b> Free 360° orbit around the trainee or coach.\n" +
                             "• <b>Mid-Drag / Shift+Drag / WASD:</b> Pan camera smoothly across the stadium turf.\n" +
                             "• <b>Scroll Wheel / Z & C:</b> Precision smooth zoom in and out.\n" +
                             "• <b>On-Screen View Toolbar:</b> Snap to Front, Side, Back, Top, or 3/4 views with 1 click!\n" +
                             "• <b>[F] Key or 'FRAME':</b> Instantly frame camera view on the moving athlete.\n" +
                             "• <b>'SYNC CAMERAS':</b> Lock both cameras together so moving one updates both in lockstep!\n" +
                             "• <b>'RESET VIEWS':</b> Restore both cameras back to default 3/4 perspective.",
                iconPath: "Assets/UI Images/icon_playback_1785596784886.jpg",
                center: false,
                offset: new Vector2(0f, -60f),
                actionText: "RESET BOTH CAMERAS",
                onAction: () => {
                    var c = CoachTraineeSplitScreenController.Instance;
                    if (c != null) c.ResetBothCameras();
                }
            ));

            // 4. Trainee Viewport HUD & Motion Loading
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "TraineeHUD",
                targetName: "Trainee_InfoCard",
                category: "3 / 8 · TRAINEE ATTEMPT",
                title: "Trainee Motion & Biomechanics",
                description: "The left viewport displays the student or trainee motion:\n\n" +
                             "• <b>Auto-Handoff:</b> Trainee attempts recorded in the coaching dashboard are automatically imported here upon opening.\n" +
                             "• <b>'LOAD TRAINEE MOTION':</b> Click to import any recorded <b>.lsc</b> file from your computer.\n" +
                             "• <b>Telemetry Header:</b> Displays active athlete profile, clip title, and precise frame counters.",
                iconPath: "Assets/UI Images/icon_recording_1785596757220.jpg",
                center: false,
                offset: new Vector2(40f, -40f)
            ));

            // 5. Coach Benchmark HUD & Dedicated Load Button
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "CoachHUD",
                targetName: "Coach_InfoCard",
                category: "4 / 8 · COACH BENCHMARK",
                title: "Coach Benchmark & Load Motion",
                description: "The right viewport displays the gold-standard benchmark:\n\n" +
                             "• <b>'LOAD COACH MOTION':</b> Load any master coach demo or ideal reference clip.\n" +
                             "• <b>Gold Accents:</b> Highlighted in gold to clearly distinguish master benchmarks from student attempts.\n" +
                             "• <b>Joint Posture Comparison:</b> Easily identify posture flaws by comparing alongside the trainee.",
                iconPath: "Assets/UI Images/icon_recording_1785596757220.jpg",
                center: false,
                offset: new Vector2(-40f, -40f)
            ));

            // 6. Dual Dedicated Timeline Bars
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "TimelineScrubber",
                targetName: "Dual_TimelineRow",
                category: "5 / 8 · DUAL TIMELINES",
                title: "Dedicated Coach & Trainee Timelines",
                description: "Both Trainee and Coach have their own dedicated timeline bar (read-only, without trimming):\n\n" +
                             "• <b>Independent Tracks:</b> Inspect each motion's duration ruler, filmstrip frames, and detected 4 stages.\n" +
                             "• <b>Synchronized Scrubbing:</b> Drag either timeline playhead to scrub both avatars together.\n" +
                             "• <b>Shared Play Control:</b> The transport bar below controls playback for both motions.",
                iconPath: "Assets/UI Images/timeline_icon.jpg",
                center: false,
                offset: new Vector2(0f, 155f)
            ));

            // 7. Transport Controls & Kinematic Speeds
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "TransportControls",
                targetName: "Center_TransportCluster",
                category: "6 / 8 · PLAYBACK TRANSPORT",
                title: "Transport Bar & Slow-Motion",
                description: "Broadcast-grade motion playback controls:\n\n" +
                             "• <b>Spacebar (or ▶ PLAY):</b> Start or pause synchronized dual playback.\n" +
                             "• <b>|◀ / ▶| (Left / Right Arrow):</b> Step backward or forward by single frames (1f).\n" +
                             "• <b>0.25x / 0.5x / 1.0x / 2.0x:</b> Switch playback speeds for ultra-slow-motion posture review.\n" +
                             "• <b>Loop Toggle:</b> Continuously loop playback for repetitive observation.",
                iconPath: "Assets/UI Images/icon_playback_1785596784886.jpg",
                center: false,
                offset: new Vector2(0f, 140f)
            ));

            // 8. Motion Sync Offset
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "SyncOffset",
                targetName: "Right_SyncOffsetCluster",
                category: "7 / 8 · TIMING ALIGNMENT",
                title: "Sync Offset Timing Alignment",
                description: "Fine-tune timing between trainee and coach:\n\n" +
                             "• <b>'-' and '+' Buttons:</b> Shift the coach motion backward or forward by single frames relative to the trainee.\n" +
                             "• <b>Impact Alignment:</b> Perfect for aligning the exact frame of ball contact or foot strike if recordings started at different times.\n" +
                             "• <b>'RESET':</b> Return offset back to 0 frames anytime.",
                iconPath: "Assets/UI Images/icon_settings_1785596770795.jpg",
                center: false,
                offset: new Vector2(-60f, 140f)
            ));

            // 9. Return to Main Studio & Selected Import Target
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "ReturnToMain",
                targetName: "Btn_BackToMain",
                category: "8 / 8 · SEAMLESS RETURN",
                title: "Seamless Session & Motion Import",
                description: "Return to your coaching session without starting over:\n\n" +
                             "• <b>Active Import Target:</b> Whichever screen (Coach or Trainee) you last clicked is highlighted and will be automatically imported back into the studio!\n" +
                             "• <b>'◀ MAIN STUDIO':</b> Click to head back to the live coaching dashboard.\n" +
                             "• <b>Zero Data Loss:</b> Your active mode, recorded motion buffers, athlete profile, and session state are preserved intact!",
                iconPath: "Assets/UI Images/motion_analysis_icon.jpg",
                center: false,
                offset: new Vector2(60f, -60f)
            ));

            // 10. Completion & Shortcuts Step (Center Modal)
            steps.Add(new CoachTraineeSplitScreenTutorialStep(
                id: "Complete",
                targetName: "",
                category: "YOU'RE ALL SET",
                title: "You're Ready to Compare!",
                description: "<b>Essential Split Screen Shortcuts:</b>\n\n" +
                             "• <b>Space:</b> Play / Pause toggle\n" +
                             "• <b>[H] or Tab:</b> Toggle Hide / Unhide UI\n" +
                             "• <b>Left / Right Arrow:</b> Previous / Next Frame (1f)\n" +
                             "• <b>Home:</b> Jump to Start\n" +
                             "• <b>[L]:</b> Loop Toggle\n" +
                             "• <b>F1:</b> Open this tutorial or view shortcuts anytime\n" +
                             "• <b>Esc:</b> Dismiss guide or unhide UI\n\n" +
                             "Click <b>'FINISH TUTORIAL'</b> below to start analyzing!",
                iconPath: "Assets/UI Images/motion_analysis_icon.jpg",
                center: true,
                offset: Vector2.zero,
                actionText: "VIEW FULL SHORTCUTS CHEAT SHEET",
                onAction: OpenShortcutsModal
            ));
        }

        #endregion

        #region Tutorial Control Flow

        public void LaunchTutorial(bool restartFromBeginning = true)
        {
            EnsureUIExists();

            if (restartFromBeginning || currentStepIndex >= steps.Count)
            {
                currentStepIndex = 0;
            }

            isTutorialActive = true;
            if (overlayRoot != null)
            {
                overlayRoot.SetActive(true);
                overlayRoot.transform.SetAsLastSibling();
            }

            if (overlayCanvasGroup != null)
            {
                overlayCanvasGroup.alpha = 1f;
                overlayCanvasGroup.blocksRaycasts = true;
                overlayCanvasGroup.interactable = true;
            }

            ApplyStep(currentStepIndex);
            Debug.Log("[LeSoCo SplitScreen] Onboarding Tutorial launched.");
        }

        public void ToggleTutorial()
        {
            if (isTutorialActive)
            {
                CloseTutorial();
            }
            else
            {
                LaunchTutorial(restartFromBeginning: false);
            }
        }

        public void SkipTutorial()
        {
            PlayerPrefs.SetInt(PREF_KEY_COMPLETED, 1);
            PlayerPrefs.Save();
            CloseTutorial();
            Debug.Log("[LeSoCo SplitScreen] Tutorial skipped. Progress remembered.");
        }

        public void CloseTutorial()
        {
            isTutorialActive = false;

            // Remember that user has closed/dismissed the tutorial so it won't auto-popup on startup
            PlayerPrefs.SetInt(PREF_KEY_COMPLETED, 1);
            PlayerPrefs.Save();

            StopSpotlightTransition();
            if (spotlightFrame != null)
            {
                spotlightFrame.gameObject.SetActive(false);
            }

            if (overlayRoot != null)
            {
                overlayRoot.SetActive(false);
            }

            if (overlayCanvasGroup != null)
            {
                overlayCanvasGroup.alpha = 0f;
                overlayCanvasGroup.blocksRaycasts = false;
                overlayCanvasGroup.interactable = false;
            }

            if (cheatSheetModal != null)
            {
                cheatSheetModal.SetActive(false);
            }

            // Restore UI visibility if it was hidden during testing
            var c = CoachTraineeSplitScreenController.Instance;
            if (c != null && c.isUIHidden)
            {
                c.SetUIVisibility(true);
            }
        }

        public void OnNextClicked()
        {
            if (currentStepIndex < steps.Count - 1)
            {
                currentStepIndex++;
                ApplyStep(currentStepIndex);
            }
            else
            {
                PlayerPrefs.SetInt(PREF_KEY_COMPLETED, 1);
                PlayerPrefs.Save();
                CloseTutorial();
                Debug.Log("[LeSoCo SplitScreen] Tutorial completed successfully!");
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

        public void ApplyStep(int index)
        {
            if (index < 0 || index >= steps.Count) return;

            CoachTraineeSplitScreenTutorialStep step = steps[index];

            // If we are not on the HideUI step, ensure UI is visible so target elements can be found and spotlighted
            if (step.stepID != "HideUI")
            {
                var c = CoachTraineeSplitScreenController.Instance;
                if (c != null && c.isUIHidden)
                {
                    c.SetUIVisibility(true);
                }
            }

            // 1. Text Readouts
            if (categoryBadgeText != null) categoryBadgeText.text = step.category.ToUpper();
            if (titleText != null) titleText.text = step.title;
            if (descriptionText != null) descriptionText.text = step.description;
            if (progressText != null) progressText.text = $"Step {index + 1} of {steps.Count}";

            // 2. Progress Bar Fill
            if (progressBarFill != null && progressBarBg != null)
            {
                float progress = steps.Count > 0 ? Mathf.Clamp01((float)(index + 1) / steps.Count) : 0f;
                progressBarFill.anchorMin = new Vector2(0f, 0f);
                progressBarFill.anchorMax = new Vector2(progress, 1f);
                progressBarFill.offsetMin = Vector2.zero;
                progressBarFill.offsetMax = Vector2.zero;
            }

            // 3. Navigation Buttons State
            if (prevButton != null)
            {
                prevButton.gameObject.SetActive(index > 0);
            }
            if (nextButtonText != null)
            {
                nextButtonText.text = (index == steps.Count - 1) ? "Finish ✓" : "Next ▶";
            }

            // 4. Step Action Button
            if (cardActionRow != null)
            {
                bool hasAction = !string.IsNullOrEmpty(step.actionButtonText) && step.actionCallback != null;
                cardActionRow.SetActive(hasAction);

                if (hasAction && cardActionButtonText != null)
                {
                    cardActionButtonText.text = step.actionButtonText;
                    cardActionButton.onClick.RemoveAllListeners();
                    cardActionButton.onClick.AddListener(() => step.actionCallback?.Invoke());
                }
            }

            // 5. Icon Loading
            UpdateStepIcon(step);

            // 6. Spotlight Cutout & Card Placement
            UpdateSpotlightAndCard(step);
        }

        private void UpdateStepIcon(CoachTraineeSplitScreenTutorialStep step)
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
#else
            if (!string.IsNullOrEmpty(step.iconPath) && File.Exists(step.iconPath))
            {
                try
                {
                    byte[] data = File.ReadAllBytes(step.iconPath);
                    Texture2D tex = new Texture2D(2, 2);
                    if (tex.LoadImage(data))
                    {
                        iconImage.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                        iconImage.gameObject.SetActive(true);
                        return;
                    }
                }
                catch { }
            }
#endif
            iconImage.gameObject.SetActive(false);
        }

        #endregion

        #region Spotlight & Card Positioning

        private GameObject FindTargetObject(string targetName)
        {
            if (string.IsNullOrEmpty(targetName)) return null;

            // Direct hierarchy lookup
            GameObject go = GameObject.Find(targetName);
            if (go != null) return go;

            // Search within canvas hierarchy
            Canvas canvas = targetCanvas != null ? targetCanvas : FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform[] transforms = canvas.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    if (transforms[i] != null && transforms[i].gameObject.name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                    {
                        return transforms[i].gameObject;
                    }
                }
            }

            return null;
        }

        private void UpdateSpotlightAndCard(CoachTraineeSplitScreenTutorialStep step)
        {
            if (overlayRoot == null) return;

            // Keep tutorial card anchored cleanly at the center so it never moves between steps
            if (cardRect != null)
            {
                cardRect.anchoredPosition = Vector2.zero;
            }

            RectTransform overlayRect = overlayRoot.GetComponent<RectTransform>();
            GameObject targetGO = FindTargetObject(step.targetObjectName);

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
                        if (badgeName.Length > 28) badgeName = badgeName.Substring(0, 28) + "...";
                        spotlightBadgeText.text = $"TARGET: {badgeName.ToUpper()}";
                    }
                    return;
                }
            }

            // Center Card Fallback
            if (fullScrim != null) fullScrim.gameObject.SetActive(true);
            if (scrimTop != null) scrimTop.gameObject.SetActive(false);
            if (scrimBottom != null) scrimBottom.gameObject.SetActive(false);
            if (scrimLeft != null) scrimLeft.gameObject.SetActive(false);
            if (scrimRight != null) scrimRight.gameObject.SetActive(false);

            StopSpotlightTransition();
            if (spotlightFrame != null)
            {
                spotlightFrame.gameObject.SetActive(false);
            }
        }

        private void UpdateScrimQuads(Vector2 center, Vector2 size)
        {
            if (overlayRoot == null) return;
            RectTransform overlayRect = overlayRoot.GetComponent<RectTransform>();
            float screenW = overlayRect.rect.width;
            float screenH = overlayRect.rect.height;

            float halfW = screenW * 0.5f;
            float halfH = screenH * 0.5f;

            float xMin = center.x - size.x * 0.5f;
            float xMax = center.x + size.x * 0.5f;
            float yMin = center.y - size.y * 0.5f;
            float yMax = center.y + size.y * 0.5f;

            // Top scrim
            if (scrimTop != null)
            {
                float topH = Mathf.Max(0f, halfH - yMax);
                scrimTop.anchorMin = new Vector2(0f, 1f);
                scrimTop.anchorMax = new Vector2(1f, 1f);
                scrimTop.pivot = new Vector2(0.5f, 1f);
                scrimTop.anchoredPosition = Vector2.zero;
                scrimTop.sizeDelta = new Vector2(screenW, topH);
            }

            // Bottom scrim
            if (scrimBottom != null)
            {
                float bottomH = Mathf.Max(0f, yMin - (-halfH));
                scrimBottom.anchorMin = new Vector2(0f, 0f);
                scrimBottom.anchorMax = new Vector2(1f, 0f);
                scrimBottom.pivot = new Vector2(0.5f, 0f);
                scrimBottom.anchoredPosition = Vector2.zero;
                scrimBottom.sizeDelta = new Vector2(screenW, bottomH);
            }

            // Left scrim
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

            // Right scrim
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

        private void StopSpotlightTransition()
        {
            if (spotlightTransitionCoroutine != null)
            {
                StopCoroutine(spotlightTransitionCoroutine);
                spotlightTransitionCoroutine = null;
            }
        }

        private void StartTransition(RectTransform targetRect, Vector2 toPos, Vector2 toSize)
        {
            if (targetRect == null) return;
            if (targetRect == spotlightFrame)
            {
                StopSpotlightTransition();
                spotlightTransitionCoroutine = StartCoroutine(LerpRectRoutine(targetRect, toPos, toSize, 0.24f));
                return;
            }
            StartCoroutine(LerpRectRoutine(targetRect, toPos, toSize, 0.24f));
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
                spotlightTransitionCoroutine = null;
            }
        }

        #endregion

        #region Procedural UI Hierarchy Builder

        public void EnsureUIExists()
        {
            if (targetCanvas == null)
            {
                targetCanvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
                if (targetCanvas == null)
                {
                    GameObject cgo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    targetCanvas = cgo.GetComponent<Canvas>();
                    targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
            }

            if (overlayRoot == null)
            {
                Transform existing = targetCanvas.transform.Find("CoachTrainee_Tutorial_Overlay");
                if (existing != null)
                {
                    overlayRoot = existing.gameObject;
                }
            }

            if (overlayRoot == null)
            {
                BuildTutorialHierarchy();
            }

            if (overlayRoot != null)
            {
                overlayRoot.transform.SetAsLastSibling();
            }
        }

        private void BuildTutorialHierarchy()
        {
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            // 1. Root Container
            overlayRoot = new GameObject("CoachTrainee_Tutorial_Overlay", typeof(RectTransform), typeof(CanvasGroup));
            overlayRoot.transform.SetParent(targetCanvas.transform, false);
            overlayRoot.transform.SetAsLastSibling();

            RectTransform rootRect = overlayRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;

            overlayCanvasGroup = overlayRoot.GetComponent<CanvasGroup>();
            overlayCanvasGroup.alpha = 1f;

            Color scrimColor = new Color(0.04f, 0.05f, 0.07f, 0.82f); // Sleek matte scrim

            // Full Scrim (used when center card is displayed)
            GameObject fullScrimGO = new GameObject("Full_Scrim", typeof(RectTransform), typeof(Image));
            fullScrimGO.transform.SetParent(overlayRoot.transform, false);
            RectTransform fsRect = fullScrimGO.GetComponent<RectTransform>();
            fsRect.anchorMin = Vector2.zero;
            fsRect.anchorMax = Vector2.one;
            fsRect.offsetMin = fsRect.offsetMax = Vector2.zero;
            fullScrim = fullScrimGO.GetComponent<Image>();
            fullScrim.color = scrimColor;
            fullScrim.raycastTarget = true;

            // 4 Cutout Scrim Quads
            scrimTop = CreateScrimQuad("Scrim_Top", overlayRoot.transform, scrimColor);
            scrimBottom = CreateScrimQuad("Scrim_Bottom", overlayRoot.transform, scrimColor);
            scrimLeft = CreateScrimQuad("Scrim_Left", overlayRoot.transform, scrimColor);
            scrimRight = CreateScrimQuad("Scrim_Right", overlayRoot.transform, scrimColor);

            // 2. Spotlight Frame
            GameObject spotGO = new GameObject("Spotlight_Frame", typeof(RectTransform));
            spotGO.transform.SetParent(overlayRoot.transform, false);
            spotlightFrame = spotGO.GetComponent<RectTransform>();
            spotlightFrame.anchorMin = new Vector2(0.5f, 0.5f);
            spotlightFrame.anchorMax = new Vector2(0.5f, 0.5f);
            spotlightFrame.pivot = new Vector2(0.5f, 0.5f);
            spotlightFrame.sizeDelta = new Vector2(300f, 200f);

            // Glowing Outer Halo
            outlineHaloImages.Clear();
            outlineHaloImages.Add(CreateGlowHalo("Halo_Top", spotGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), Vector2.zero));
            outlineHaloImages.Add(CreateGlowHalo("Halo_Bottom", spotGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 14f), Vector2.zero));
            outlineHaloImages.Add(CreateGlowHalo("Halo_Left", spotGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(14f, 0f), Vector2.zero));
            outlineHaloImages.Add(CreateGlowHalo("Halo_Right", spotGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), Vector2.zero));

            // Borders
            outlineBorderImages.Clear();
            GameObject bordersGO = new GameObject("Borders_Container", typeof(RectTransform));
            bordersGO.transform.SetParent(spotGO.transform, false);
            RectTransform bordRect = bordersGO.GetComponent<RectTransform>();
            bordRect.anchorMin = Vector2.zero; bordRect.anchorMax = Vector2.one;
            bordRect.offsetMin = bordRect.offsetMax = Vector2.zero;

            outlineBorderImages.Add(CreateBorderEdge("Border_Top", bordersGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 3f), Vector2.zero));
            outlineBorderImages.Add(CreateBorderEdge("Border_Bottom", bordersGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), Vector2.zero));
            outlineBorderImages.Add(CreateBorderEdge("Border_Left", bordersGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), Vector2.zero));
            outlineBorderImages.Add(CreateBorderEdge("Border_Right", bordersGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(3f, 0f), Vector2.zero));

            // Corner Brackets
            outlineCornerImages.Clear();
            GameObject cornersGO = new GameObject("Corners_Container", typeof(RectTransform));
            cornersGO.transform.SetParent(spotGO.transform, false);
            RectTransform crnRect = cornersGO.GetComponent<RectTransform>();
            crnRect.anchorMin = Vector2.zero; crnRect.anchorMax = Vector2.one;
            crnRect.offsetMin = crnRect.offsetMax = Vector2.zero;

            // TL, TR, BL, BR brackets
            outlineCornerImages.Add(CreateCornerBracket("TL_H", cornersGO.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, 4f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("TL_V", cornersGO.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, 20f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("TR_H", cornersGO.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(20f, 4f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("TR_V", cornersGO.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(4f, 20f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("BL_H", cornersGO.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 4f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("BL_V", cornersGO.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 20f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("BR_H", cornersGO.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(20f, 4f), Vector2.zero));
            outlineCornerImages.Add(CreateCornerBracket("BR_V", cornersGO.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(4f, 20f), Vector2.zero));

            // Spotlight Target Badge
            GameObject badgeTagGO = new GameObject("Spotlight_Badge", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            badgeTagGO.transform.SetParent(spotGO.transform, false);
            RectTransform bdgRect = badgeTagGO.GetComponent<RectTransform>();
            bdgRect.anchorMin = new Vector2(0f, 1f);
            bdgRect.anchorMax = new Vector2(0f, 1f);
            bdgRect.pivot = new Vector2(0f, 0f);
            bdgRect.anchoredPosition = new Vector2(0f, 8f);
            bdgRect.sizeDelta = new Vector2(260f, 24f);

            Image bdgImg = badgeTagGO.GetComponent<Image>();
            bdgImg.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            ModernUITheme.ApplyCardOutline(badgeTagGO, new Color(0.22f, 0.74f, 0.97f, 0.6f));

            HorizontalLayoutGroup bHLG = badgeTagGO.GetComponent<HorizontalLayoutGroup>();
            bHLG.padding = new RectOffset(8, 8, 0, 0);
            bHLG.spacing = 6f;
            bHLG.childControlWidth = false;
            bHLG.childControlHeight = true;
            bHLG.childAlignment = TextAnchor.MiddleLeft;

            GameObject dotGO = new GameObject("Dot", typeof(RectTransform), typeof(Image));
            dotGO.transform.SetParent(badgeTagGO.transform, false);
            dotGO.GetComponent<RectTransform>().sizeDelta = new Vector2(7f, 7f);
            spotlightBadgeDot = dotGO.GetComponent<Image>();
            spotlightBadgeDot.color = new Color(0.22f, 0.74f, 0.97f);

            GameObject tagTxtGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            tagTxtGO.transform.SetParent(badgeTagGO.transform, false);
            tagTxtGO.GetComponent<RectTransform>().sizeDelta = new Vector2(230f, 22f);
            spotlightBadgeText = tagTxtGO.GetComponent<TextMeshProUGUI>();
            spotlightBadgeText.font = font;
            spotlightBadgeText.text = "TARGET: HIDE UI [H]";
            spotlightBadgeText.fontSize = 10f;
            spotlightBadgeText.fontStyle = FontStyles.Bold;
            spotlightBadgeText.color = new Color(0.22f, 0.74f, 0.97f);
            spotlightBadgeText.alignment = TextAlignmentOptions.MidlineLeft;

            spotGO.SetActive(false);

            // 3. Floating Modal Card (DaVinci Resolve Dark Slate)
            GameObject cardGO = new GameObject("Tutorial_Card", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
            cardGO.transform.SetParent(overlayRoot.transform, false);
            cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(480f, 500f);

            cardBackgroundImage = cardGO.GetComponent<Image>();
            cardBackgroundImage.color = ModernUITheme.ResolvePanelBg; // #18191E sleek obsidian slate
            ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

            Outline cardShadow = cardGO.GetComponent<Outline>();
            cardShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            cardShadow.effectDistance = new Vector2(3f, -4f);

            VerticalLayoutGroup cardVLG = cardGO.GetComponent<VerticalLayoutGroup>();
            cardVLG.padding = new RectOffset(24, 24, 20, 20);
            cardVLG.spacing = 12f;
            cardVLG.childControlWidth = true;
            cardVLG.childControlHeight = true;
            cardVLG.childForceExpandWidth = true;
            cardVLG.childForceExpandHeight = false;

            // --- HEADER ROW (Category Tag + Close Button) ---
            GameObject headerRow = new GameObject("Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerRow.transform.SetParent(cardGO.transform, false);
            LayoutElement headerLE = headerRow.GetComponent<LayoutElement>();
            headerLE.minHeight = headerLE.preferredHeight = 28f;
            headerLE.flexibleHeight = 0f;
            HorizontalLayoutGroup hHLG = headerRow.GetComponent<HorizontalLayoutGroup>();
            hHLG.childControlWidth = true; hHLG.childControlHeight = true;
            hHLG.childForceExpandWidth = false; hHLG.childForceExpandHeight = false;
            hHLG.childAlignment = TextAnchor.MiddleLeft;

            GameObject catGO = new GameObject("Category_Badge", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            catGO.transform.SetParent(headerRow.transform, false);
            catGO.GetComponent<LayoutElement>().flexibleWidth = 1f;
            categoryBadgeText = catGO.GetComponent<TextMeshProUGUI>();
            categoryBadgeText.font = font;
            categoryBadgeText.fontSize = 11f;
            categoryBadgeText.fontStyle = FontStyles.Bold;
            categoryBadgeText.color = ModernUITheme.TextAccentCyan;
            categoryBadgeText.alignment = TextAlignmentOptions.MidlineLeft;

            closeButton = CreateCloseCardButton("Btn_Close", headerRow.transform, 26f, font, CloseTutorial);

            // --- TITLE ---
            GameObject titleGO = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            titleGO.transform.SetParent(cardGO.transform, false);
            LayoutElement titleLE = titleGO.GetComponent<LayoutElement>();
            titleLE.minHeight = titleLE.preferredHeight = 26f;
            titleLE.flexibleHeight = 0f;
            titleText = titleGO.GetComponent<TextMeshProUGUI>();
            titleText.font = font;
            titleText.fontSize = 16f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = ModernUITheme.TextPrimary;
            titleText.alignment = TextAlignmentOptions.MidlineLeft;

            // --- BODY (Icon + Description) ---
            GameObject bodyGO = new GameObject("Body_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bodyGO.transform.SetParent(cardGO.transform, false);
            LayoutElement bodyLE = bodyGO.GetComponent<LayoutElement>();
            bodyLE.minHeight = 225f;
            bodyLE.flexibleHeight = 1f;
            HorizontalLayoutGroup bRowHLG = bodyGO.GetComponent<HorizontalLayoutGroup>();
            bRowHLG.spacing = 14f;
            bRowHLG.childControlWidth = true;
            bRowHLG.childControlHeight = true;
            bRowHLG.childForceExpandWidth = false;
            bRowHLG.childForceExpandHeight = false;
            bRowHLG.childAlignment = TextAnchor.UpperLeft;

            // Thumbnail Icon
            GameObject iconBox = new GameObject("Icon_Box", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconBox.transform.SetParent(bodyGO.transform, false);
            LayoutElement ibLE = iconBox.GetComponent<LayoutElement>();
            ibLE.minWidth = ibLE.preferredWidth = 60f;
            ibLE.minHeight = ibLE.preferredHeight = 60f;
            ibLE.flexibleWidth = ibLE.flexibleHeight = 0f;
            iconImage = iconBox.GetComponent<Image>();
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            ModernUITheme.ApplyCardOutline(iconBox, ModernUITheme.ResolveBorderSubtle);

            // Description Text
            GameObject descGO = new GameObject("Description", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            descGO.transform.SetParent(bodyGO.transform, false);
            LayoutElement descLE = descGO.GetComponent<LayoutElement>();
            descLE.flexibleWidth = 1f;
            descLE.flexibleHeight = 1f;
            descriptionText = descGO.GetComponent<TextMeshProUGUI>();
            descriptionText.font = font;
            descriptionText.fontSize = 12f;
            descriptionText.color = ModernUITheme.TextSecondary;
            descriptionText.lineSpacing = 5f;
            descriptionText.alignment = TextAlignmentOptions.TopLeft;

            // --- ACTION BUTTON ROW (Optional interactive button) ---
            cardActionRow = new GameObject("Action_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            cardActionRow.transform.SetParent(cardGO.transform, false);
            LayoutElement actionLE = cardActionRow.GetComponent<LayoutElement>();
            actionLE.minHeight = actionLE.preferredHeight = 32f;
            actionLE.flexibleHeight = 0f;
            HorizontalLayoutGroup aHLG = cardActionRow.GetComponent<HorizontalLayoutGroup>();
            aHLG.childControlWidth = true; aHLG.childControlHeight = true;
            aHLG.childForceExpandWidth = true; aHLG.childForceExpandHeight = false;

            GameObject actBtnGO = CreateCardButton("Btn_StepAction", "ACTION", cardActionRow.transform, new Vector2(0f, 32f), ModernUITheme.BtnSnapshot, Color.white, font);
            ModernUITheme.ApplyButtonOutline(actBtnGO, new Color(0.39f, 0.28f, 0.75f, 0.8f));
            cardActionButton = actBtnGO.GetComponent<Button>();
            cardActionButtonText = actBtnGO.GetComponentInChildren<TextMeshProUGUI>();
            cardActionRow.SetActive(false);

            // --- FOOTER ROW ---
            GameObject footerGO = new GameObject("Footer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            footerGO.transform.SetParent(cardGO.transform, false);
            LayoutElement footerLE = footerGO.GetComponent<LayoutElement>();
            footerLE.minHeight = footerLE.preferredHeight = 96f;
            footerLE.flexibleHeight = 0f;
            VerticalLayoutGroup fVLG = footerGO.GetComponent<VerticalLayoutGroup>();
            fVLG.spacing = 10f;
            fVLG.childControlWidth = true;
            fVLG.childControlHeight = true;
            fVLG.childForceExpandWidth = true;
            fVLG.childForceExpandHeight = false;

            // Progress text & Bar
            GameObject progRow = new GameObject("Progress_Row", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            progRow.transform.SetParent(footerGO.transform, false);
            LayoutElement progRowLE = progRow.GetComponent<LayoutElement>();
            progRowLE.minHeight = progRowLE.preferredHeight = 24f;
            progRowLE.flexibleHeight = 0f;
            VerticalLayoutGroup pVLG = progRow.GetComponent<VerticalLayoutGroup>();
            pVLG.spacing = 4f;
            pVLG.childControlWidth = true;
            pVLG.childControlHeight = true;
            pVLG.childForceExpandWidth = true;
            pVLG.childForceExpandHeight = false;

            GameObject pTxtGO = new GameObject("Progress_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            pTxtGO.transform.SetParent(progRow.transform, false);
            LayoutElement pTxtLE = pTxtGO.GetComponent<LayoutElement>();
            pTxtLE.minHeight = pTxtLE.preferredHeight = 16f;
            pTxtLE.flexibleHeight = 0f;
            progressText = pTxtGO.GetComponent<TextMeshProUGUI>();
            progressText.font = font;
            progressText.fontSize = 11f;
            progressText.fontStyle = FontStyles.Bold;
            progressText.color = ModernUITheme.TextMuted;
            progressText.alignment = TextAlignmentOptions.MidlineLeft;
            progressText.text = "Step 1 of 10";

            GameObject pbBgGO = new GameObject("Progress_Bar_Bg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            pbBgGO.transform.SetParent(progRow.transform, false);
            progressBarBg = pbBgGO.GetComponent<RectTransform>();
            LayoutElement pbBgLE = pbBgGO.GetComponent<LayoutElement>();
            pbBgLE.minHeight = pbBgLE.preferredHeight = 4f;
            pbBgLE.flexibleHeight = 0f;
            pbBgGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;

            GameObject pbFillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            pbFillGO.transform.SetParent(pbBgGO.transform, false);
            progressBarFill = pbFillGO.GetComponent<RectTransform>();
            progressBarFill.anchorMin = new Vector2(0f, 0f);
            progressBarFill.anchorMax = new Vector2(1f / Mathf.Max(1, steps.Count), 1f);
            progressBarFill.pivot = new Vector2(0f, 0.5f);
            progressBarFill.offsetMin = Vector2.zero;
            progressBarFill.offsetMax = Vector2.zero;
            pbFillGO.GetComponent<Image>().color = ModernUITheme.TextAccentCyan;

            // Checkbox: Show on startup
            GameObject startupRow = new GameObject("Startup_Toggle_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            startupRow.transform.SetParent(footerGO.transform, false);
            LayoutElement startupLE = startupRow.GetComponent<LayoutElement>();
            startupLE.minHeight = startupLE.preferredHeight = 18f;
            startupLE.flexibleHeight = 0f;
            HorizontalLayoutGroup sHLG = startupRow.GetComponent<HorizontalLayoutGroup>();
            sHLG.spacing = 8f;
            sHLG.childControlWidth = false; sHLG.childControlHeight = false;
            sHLG.childForceExpandWidth = false; sHLG.childForceExpandHeight = false;
            sHLG.childAlignment = TextAnchor.MiddleLeft;

            GameObject chkBoxGO = new GameObject("Checkbox", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            chkBoxGO.transform.SetParent(startupRow.transform, false);
            RectTransform chkRect = chkBoxGO.GetComponent<RectTransform>();
            chkRect.sizeDelta = new Vector2(16f, 16f);
            startupCheckboxImage = chkBoxGO.GetComponent<Image>();
            startupCheckboxImage.color = showOnStartup ? ModernUITheme.TextAccentCyan : ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(chkBoxGO, ModernUITheme.ResolveBorder);

            GameObject chkMarkGO = new GameObject("Checkmark", typeof(RectTransform), typeof(TextMeshProUGUI));
            chkMarkGO.transform.SetParent(chkBoxGO.transform, false);
            RectTransform cmRect = chkMarkGO.GetComponent<RectTransform>();
            cmRect.anchorMin = Vector2.zero; cmRect.anchorMax = Vector2.one;
            cmRect.offsetMin = cmRect.offsetMax = Vector2.zero;
            TextMeshProUGUI cmTMP = chkMarkGO.GetComponent<TextMeshProUGUI>();
            cmTMP.font = font;
            cmTMP.text = "✓";
            cmTMP.fontSize = 11f;
            cmTMP.fontStyle = FontStyles.Bold;
            cmTMP.color = Color.white;
            cmTMP.alignment = TextAlignmentOptions.Center;
            startupCheckmark = chkMarkGO;
            startupCheckmark.SetActive(showOnStartup);

            GameObject stLabelGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            stLabelGO.transform.SetParent(startupRow.transform, false);
            TextMeshProUGUI stLabelTMP = stLabelGO.GetComponent<TextMeshProUGUI>();
            stLabelTMP.font = font;
            stLabelTMP.text = "Show tutorial on split screen startup";
            stLabelTMP.fontSize = 11f;
            stLabelTMP.color = ModernUITheme.TextMuted;
            stLabelTMP.alignment = TextAlignmentOptions.MidlineLeft;

            Button chkBtn = chkBoxGO.GetComponent<Button>();
            chkBtn.onClick.AddListener(() => {
                showOnStartup = !showOnStartup;
                PlayerPrefs.SetInt(PREF_KEY_SHOW_ON_STARTUP, showOnStartup ? 1 : 0);
                PlayerPrefs.Save();
                if (startupCheckboxImage != null) startupCheckboxImage.color = showOnStartup ? ModernUITheme.TextAccentCyan : ModernUITheme.ResolveCardBg;
                if (startupCheckmark != null) startupCheckmark.SetActive(showOnStartup);
            });

            // Action Buttons Row (Skip, Prev, Next)
            GameObject btnRow = new GameObject("Nav_Buttons_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            btnRow.transform.SetParent(footerGO.transform, false);
            LayoutElement navBtnLE = btnRow.GetComponent<LayoutElement>();
            navBtnLE.minHeight = navBtnLE.preferredHeight = 34f;
            navBtnLE.flexibleHeight = 0f;
            HorizontalLayoutGroup nbHLG = btnRow.GetComponent<HorizontalLayoutGroup>();
            nbHLG.spacing = 10f;
            nbHLG.childControlWidth = true; nbHLG.childControlHeight = true;
            nbHLG.childForceExpandWidth = false; nbHLG.childForceExpandHeight = true;

            // [ SKIP TOUR ]
            GameObject skipBtnGO = CreateCardButton("Btn_Skip", "Skip Tour", btnRow.transform, new Vector2(100f, 32f), ModernUITheme.ResolveCardBg, ModernUITheme.TextMuted, font);
            skipButton = skipBtnGO.GetComponent<Button>();
            skipButton.onClick.AddListener(SkipTutorial);

            // Spacer
            GameObject spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(btnRow.transform, false);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;

            // [ < PREVIOUS ]
            GameObject prevBtnGO = CreateCardButton("Btn_Prev", "◀ Previous", btnRow.transform, new Vector2(100f, 32f), ModernUITheme.ResolveCardBg, ModernUITheme.TextPrimary, font);
            prevButton = prevBtnGO.GetComponent<Button>();
            prevButton.onClick.AddListener(OnPrevClicked);

            // [ NEXT > ]
            GameObject nextBtnGO = CreateCardButton("Btn_Next", "Next ▶", btnRow.transform, new Vector2(110f, 32f), ModernUITheme.BtnSnapshot, Color.white, font);
            nextButton = nextBtnGO.GetComponent<Button>();
            nextButton.onClick.AddListener(OnNextClicked);
            nextButtonText = nextBtnGO.GetComponentInChildren<TextMeshProUGUI>();
            ModernUITheme.ApplyButtonOutline(nextBtnGO, new Color(0.39f, 0.28f, 0.75f, 0.8f));

            overlayRoot.SetActive(false);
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

        private Image CreateBorderEdge(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 pos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.pivot = pivot; rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.color = new Color(0.22f, 0.74f, 0.97f, 0.9f);
            img.raycastTarget = false;
            return img;
        }

        private Image CreateGlowHalo(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 pos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.pivot = pivot; rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.color = new Color(0.15f, 0.50f, 0.85f, 0.25f);
            img.raycastTarget = false;
            return img;
        }

        private Image CreateCornerBracket(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta, Vector2 pos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.pivot = anchorMin; rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.color = new Color(0.80f, 0.94f, 1.0f);
            img.raycastTarget = false;
            return img;
        }

        private GameObject CreateCardButton(string name, string text, Transform parent, Vector2 size, Color bgColor, Color textColor, TMP_FontAsset font)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            RectTransform rt = btnGO.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            LayoutElement le = btnGO.GetComponent<LayoutElement>();
            if (size.x > 0) { le.minWidth = le.preferredWidth = size.x; }
            if (size.y > 0) { le.minHeight = le.preferredHeight = size.y; }

            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            ModernUITheme.ApplyCardOutline(btnGO, ModernUITheme.ResolveBorder);

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(btnGO.transform, false);
            RectTransform trt = txtGO.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = 12f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;

            return btnGO;
        }

        private Button CreateCloseCardButton(string name, Transform parent, float size, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            // U+00D7 (×) is present in LiberationSans SDF, whereas U+2715 (✕) renders as a missing-glyph box.
            GameObject closeBtnGO = CreateCardButton(name, "\u00D7", parent, new Vector2(size, size), ModernUITheme.ResolveCardBg, ModernUITheme.TextSecondary, font);
            LayoutElement le = closeBtnGO.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.flexibleWidth = 0f;
                le.flexibleHeight = 0f;
            }
            TextMeshProUGUI tmp = closeBtnGO.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.fontSize = 18f;
                tmp.raycastTarget = false;
            }
            Button btn = closeBtnGO.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            return btn;
        }

        #endregion

        #region Shortcuts Cheat Sheet Modal

        public void OpenShortcutsModal()
        {
            if (cheatSheetModal != null)
            {
                cheatSheetModal.SetActive(true);
                cheatSheetModal.transform.SetAsLastSibling();
                return;
            }

            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            cheatSheetModal = new GameObject("Modal_ShortcutsCheatSheet", typeof(RectTransform), typeof(Image));
            cheatSheetModal.transform.SetParent(overlayRoot.transform, false);
            cheatSheetModal.transform.SetAsLastSibling();

            RectTransform rootRect = cheatSheetModal.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero; rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
            cheatSheetModal.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.07f, 0.88f);

            GameObject cardGO = new GameObject("Card_Shortcuts", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            cardGO.transform.SetParent(cheatSheetModal.transform, false);
            RectTransform cRect = cardGO.GetComponent<RectTransform>();
            cRect.anchorMin = cRect.anchorMax = cRect.pivot = new Vector2(0.5f, 0.5f);
            cRect.anchoredPosition = Vector2.zero;
            cRect.sizeDelta = new Vector2(620f, 480f);
            cardGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

            VerticalLayoutGroup vlg = cardGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(26, 26, 20, 20);
            vlg.spacing = 14f;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            // Header
            GameObject headerGO = new GameObject("Header", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerGO.transform.SetParent(cardGO.transform, false);
            LayoutElement headerLE = headerGO.GetComponent<LayoutElement>();
            headerLE.minHeight = headerLE.preferredHeight = 28f;
            headerLE.flexibleHeight = 0f;
            var hHLG = headerGO.GetComponent<HorizontalLayoutGroup>();
            hHLG.childControlWidth = true;
            hHLG.childControlHeight = true;
            hHLG.childForceExpandWidth = false;
            hHLG.childForceExpandHeight = false;
            hHLG.childAlignment = TextAnchor.MiddleLeft;

            GameObject titleGO = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            titleGO.transform.SetParent(headerGO.transform, false);
            titleGO.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var titleTMP = titleGO.GetComponent<TextMeshProUGUI>();
            titleTMP.font = font;
            titleTMP.text = "⌨ SPLIT SCREEN KEYBOARD SHORTCUTS";
            titleTMP.fontSize = 15f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = ModernUITheme.TextAccentCyan;
            titleTMP.alignment = TextAlignmentOptions.MidlineLeft;

            CreateCloseCardButton("Btn_CloseShortcuts", headerGO.transform, 26f, font, () => cheatSheetModal.SetActive(false));

            // Content
            string shortcutsTable =
                "<b>PLAYBACK & SCRUBBING</b>\n" +
                "• <b>Spacebar</b> — Play / Pause synchronized dual playback\n" +
                "• <b>Left / Right Arrow</b> — Step backward / forward by 1 frame (1f)\n" +
                "• <b>Home</b> — Jump playhead directly to frame 0\n" +
                "• <b>[L]</b> — Loop playback toggle on / off\n\n" +
                "<b>UI VISIBILITY & IMMERSIVE VIEW</b>\n" +
                "• <b>[H] or Tab</b> — Toggle Hide / Unhide all interface HUD overlays\n" +
                "• <b>Double-Click Turf</b> — Instantly unhide UI when concealed\n" +
                "• <b>Escape</b> — Restore UI if hidden, or dismiss guide\n\n" +
                "<b>3D DUAL-VIEWPORT CAMERAS</b>\n" +
                "• <b>Left / Right Drag or Q / E</b> — Free 360° orbit around avatar\n" +
                "• <b>Mid / Shift+Drag or WASD</b> — Pan camera smoothly across the stadium turf\n" +
                "• <b>Scroll Wheel or Z / C</b> — Precision smooth zoom in / out\n" +
                "• <b>Double-Click Avatar/Turf</b> — Smoothly flow and focus camera on clicked joint\n" +
                "• <b>[F] Key</b> — Frame character model in center of view\n" +
                "• <b>[1-5] or NumPad [1,3,7,9]</b> — Quick snap to Front, Side, Back, or Top views\n" +
                "• <b>On-Screen Camera Toolbar</b> — 1-click preset pills and orbit/zoom buttons\n\n" +
                "<b>HELP & SHORTCUTS</b>\n" +
                "• <b>F1</b> — Open / Close this tutorial and shortcuts guide\n" +
                "• <b>Escape</b> — Dismiss current dialog or close shortcuts";

            GameObject textGO = new GameObject("Shortcuts_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            textGO.transform.SetParent(cardGO.transform, false);
            textGO.GetComponent<LayoutElement>().minHeight = 280f;
            var txtTMP = textGO.GetComponent<TextMeshProUGUI>();
            txtTMP.font = font;
            txtTMP.text = shortcutsTable;
            txtTMP.fontSize = 12f;
            txtTMP.color = ModernUITheme.TextPrimary;
            txtTMP.lineSpacing = 5f;

            // Done Button
            GameObject doneBtnGO = CreateCardButton("Btn_Done", "GOT IT · CLOSE SHORTCUTS", cardGO.transform, new Vector2(220f, 36f), ModernUITheme.BtnSnapshot, Color.white, font);
            doneBtnGO.GetComponent<LayoutElement>().preferredHeight = 36f;
            ModernUITheme.ApplyButtonOutline(doneBtnGO, new Color(0.39f, 0.28f, 0.75f, 0.8f));
            doneBtnGO.GetComponent<Button>().onClick.AddListener(() => cheatSheetModal.SetActive(false));
        }

        [ContextMenu("Reset Completed Flag & Re-Launch")]
        public void ResetAndLaunch()
        {
            PlayerPrefs.DeleteKey(PREF_KEY_COMPLETED);
            PlayerPrefs.Save();
            LaunchTutorial(true);
        }

        #endregion
    }
}
